using HarmonyLib;
using System.IO;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GunsawMultiplayer.Sawdium;

internal sealed class DistanceChecks : IDisposable
{
    private const int Period = 30;
    private readonly List<DistanceCheckSlot>[] slots = new List<DistanceCheckSlot>[Period];
    private int next;

    public DistanceChecks()
    {
        for (int i = 0; i < Period; i++) slots[i] = new();
    }

    public int Collect(Scene scene)
    {
        if (!SupportsTimer()) return 0;
        int count = 0;
        foreach (var target in Object.FindObjectsOfType<ObjectUnloader>())
        {
            if (!target || !target.isActiveAndEnabled || target.gameObject.scene != scene ||
                !target.sprite || target.checkTimer == 0 || target.checkTimer > Period) continue;
            int index = (next + target.checkTimer - 1) % Period;
            var slot = target.gameObject.AddComponent<DistanceCheckSlot>();
            slot.Bind(this, target, index);
            slots[index].Add(slot);
            target.enabled = false;
            count++;
        }
        return count;
    }

    private static bool SupportsTimer()
    {
        var update = AccessTools.Method(typeof(ObjectUnloader), nameof(ObjectUnloader.Update));
        if (update == null || Harmony.GetPatchInfo(update)?.Owners.Count > 0) return false;
        var body = update.GetMethodBody()?.GetILAsByteArray();
        if (body == null) return false;
        int timer = AccessTools.Field(typeof(ObjectUnloader), nameof(ObjectUnloader.checkTimer)).MetadataToken;
        int check = AccessTools.Method(typeof(ObjectUnloader), nameof(ObjectUnloader.CheckDistance)).MetadataToken;
        using var reader = new BinaryReader(new MemoryStream(body));
        bool Is(OpCode code) => reader.BaseStream.Position < body.Length && reader.ReadByte() == code.Value;
        return body.Length == 38 && Is(OpCodes.Ldarg_0) && Is(OpCodes.Ldarg_0) &&
            Is(OpCodes.Ldfld) && reader.ReadInt32() == timer && Is(OpCodes.Ldc_I4_1) &&
            Is(OpCodes.Sub) && Is(OpCodes.Conv_U1) && Is(OpCodes.Stfld) && reader.ReadInt32() == timer &&
            Is(OpCodes.Ldarg_0) && Is(OpCodes.Ldfld) && reader.ReadInt32() == timer &&
            Is(OpCodes.Brtrue_S) && reader.ReadByte() == 14 && Is(OpCodes.Ldarg_0) &&
            Is(OpCodes.Ldc_I4_S) && reader.ReadByte() == Period && Is(OpCodes.Stfld) && reader.ReadInt32() == timer &&
            Is(OpCodes.Ldarg_0) && Is(OpCodes.Call) && reader.ReadInt32() == check && Is(OpCodes.Ret);
    }

    public void Tick()
    {
        var due = slots[next];
        next = (next + 1) % Period;
        for (int i = due.Count - 1; i >= 0; --i)
        {
            var slot = due[i];
            if (!slot || !slot.Run())
                due.RemoveAt(i);
        }
    }

    public byte Remaining(int index) => (byte)((index + Period - next) % Period + 1);

    public void Dispose()
    {
        foreach (var group in slots)
        {
            foreach (var slot in group)
                if (slot) slot.Release();
            group.Clear();
        }
        next = 0;
    }
}

internal sealed class DistanceCheckSlot : MonoBehaviour
{
    [SerializeField] private ObjectUnloader target = null!;
    private DistanceChecks? owner;
    private int index;

    private void Awake()
    {
        if (target && target.gameObject == gameObject)
        {
            target.enabled = true;
            Destroy(this);
        }
    }

    public void Bind(DistanceChecks checks, ObjectUnloader unloader, int group)
    {
        owner = checks;
        target = unloader;
        index = group;
    }

    public bool Run()
    {
        if (owner == null || !target || target.enabled)
        {
            Release();
            return false;
        }
        target.checkTimer = 1;
        target.Update();
        return true;
    }

    private void OnDisable() => Release();

    public void Release()
    {
        if (owner == null) return;
        var checks = owner;
        owner = null;
        if (target && !target.enabled)
        {
            target.checkTimer = checks.Remaining(index);
            target.enabled = true;
        }
        Destroy(this);
    }
}
