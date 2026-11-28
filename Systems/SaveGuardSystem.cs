using System;
using System.IO;
using System.Reflection;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.IO;
using Terraria.ModLoader;
using SodiumTerraria.Config;

namespace SodiumTerraria.Systems;

/// <summary>
/// Small, byte-identical save-path optimization.
///
/// Vanilla serializes the world into a MemoryStream, then calls ToArray() to
/// make a second full-size copy before writing it. We replace that copy with
/// MemoryStream.GetBuffer() and use MemoryStream.Length for the write length.
/// The written bytes are unchanged; only the redundant allocation/copy is gone.
///
/// BinaryWriter normally closes its underlying stream when disposed. ToArray()
/// is legal after close, but GetBuffer()/Length are not, so we also switch the
/// BinaryWriter to leaveOpen:true. The MemoryStream's own using still disposes it.
/// </summary>
public sealed class SaveGuardSystem : ModSystem
{
    private static bool _applied;

    public override void PostSetupContent()
    {
        if (SodiumConfig.Instance?.EnableSaveGuard != true)
        {
            return;
        }

        Apply();
    }

    private static void Apply()
    {
        if (_applied)
        {
            return;
        }

        try
        {
            MethodInfo? method = typeof(WorldFile).GetMethod(
                "InternalSaveWorld",
                BindingFlags.Static | BindingFlags.NonPublic);

            if (method is null)
            {
                Log("WorldFile.InternalSaveWorld was not found; SaveGuard disabled.");
                return;
            }

            MonoModHooks.Modify(method, Patch);
            _applied = true;
        }
        catch (Exception e)
        {
            Log($"SaveGuard could not be applied: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Patch(ILContext il)
    {
        try
        {
            ILCursor cursor = new(il);

            MethodReference binaryWriterCtor = il.Module.ImportReference(
                typeof(BinaryWriter).GetConstructor(new[] { typeof(Stream), typeof(Encoding), typeof(bool) })!);
            MethodReference utf8Getter = il.Module.ImportReference(
                typeof(Encoding).GetProperty(nameof(Encoding.UTF8))!.GetGetMethod()!);
            MethodReference getBuffer = il.Module.ImportReference(
                typeof(MemoryStream).GetMethod(nameof(MemoryStream.GetBuffer))!);
            MethodReference getLength = il.Module.ImportReference(
                typeof(MemoryStream).GetMethod("get_Length")!);

            // 1. Find the writer construction (Stream-only ctor).
            if (!cursor.TryGotoNext(
                    MoveType.Before,
                    i => i.OpCode == OpCodes.Newobj
                         && i.Operand is MethodReference ctor
                         && ctor.DeclaringType.FullName == "System.IO.BinaryWriter"
                         && ctor.Parameters.Count == 1))
            {
                Log("SaveGuard: BinaryWriter construction not found; leaving vanilla save path.");
                return;
            }

            // Insert: stream, Encoding.UTF8, true, newobj BinaryWriter(Stream, Encoding, bool)
            int newobjIndex = cursor.Index;
            cursor.Emit(OpCodes.Call, utf8Getter);
            cursor.Emit(OpCodes.Ldc_I4_1);
            il.Body.Instructions[newobjIndex + 2].Operand = binaryWriterCtor;

            // 2. Find the ToArray call and the stream local feeding it.
            if (!cursor.TryGotoNext(
                    MoveType.After,
                    i => i.OpCode == OpCodes.Callvirt
                         && i.Operand is MethodReference method
                         && method.DeclaringType.FullName == "System.IO.MemoryStream"
                         && method.Name == "ToArray"))
            {
                Log("SaveGuard: ToArray call not found; leaving vanilla save path.");
                return;
            }

            Instruction toArray = cursor.Previous;
            Instruction loadStream = toArray.Previous;
            if (loadStream.Operand is not VariableDefinition streamLocal)
            {
                Log("SaveGuard: could not identify the world MemoryStream local; leaving vanilla save path.");
                return;
            }

            // 3. Find the byte-array length calculation immediately following it.
            if (!cursor.TryGotoNext(MoveType.Before, i => i.OpCode == OpCodes.Ldlen))
            {
                Log("SaveGuard: couldn't find the serialized-length calculation; leaving vanilla save path.");
                return;
            }

            Instruction ldlen = cursor.Next!;
            Instruction loadArray = cursor.Previous;

            // All matches found; now apply the copy-free path.
            toArray.OpCode = OpCodes.Callvirt;
            toArray.Operand = getBuffer;

            // Replace: ldloc array; ldlen
            // With:    ldloc stream; callvirt MemoryStream.get_Length
            // The following conv.i4/stloc still stores the correct int length.
            loadArray.OpCode = OpCodes.Ldloc_S;
            loadArray.Operand = streamLocal;
            ldlen.OpCode = OpCodes.Callvirt;
            ldlen.Operand = getLength;

            Log("SaveGuard applied: removed the redundant MemoryStream.ToArray() copy.");
        }
        catch (Exception e)
        {
            Log($"SaveGuard IL patch failed: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Log(string message)
    {
        SodiumTerraria.Instance?.Logger.Info(message);
    }
}
