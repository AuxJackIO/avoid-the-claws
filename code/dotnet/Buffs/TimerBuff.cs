using AvoidClaws.Data.State;
using AvoidClaws.Glue.Managers;
using Godot;

namespace AvoidClaws.Buffs;

public partial class TimerBuff : Buff
{
    [Export]
    public float SecondsToLive { get; protected set; } = 5f;

    /// <summary>
    ///     Tick this buff is removed on. An absolute tick, so re-simulating ticks doesn't shorten the buff.
    /// </summary>
    public uint? ExpiresOnTick { get; private set; }

    protected override void OnAttachedCustom(uint tick)
    {
        base.OnAttachedCustom(tick);

        // Already calculated/set on clients from the server's state
        ExpiresOnTick ??= tick + (uint)Mathf.CeilToInt(Mathf.Max(SecondsToLive, 0f) * NetworkManager.NetworkTicksPerSecond);
    }

    public override void HandleNetTick(uint tick)
    {
        base.HandleNetTick(tick);

        if (!CoreProcessingEnabled)
            return;

        if (tick >= ExpiresOnTick)
            ParentActor?.RemoveBuff(this, tick);
    }

    protected override void WriteCurrentStateIntoCustom(in ObjectState stateBuffer)
    {
        base.WriteCurrentStateIntoCustom(stateBuffer);
        stateBuffer.Put(ExpiresOnTick ?? 0);
    }

    protected override void SetCurrentStateCustom(in ObjectState objectState)
    {
        base.SetCurrentStateCustom(objectState);
        ExpiresOnTick = objectState.ReadUInt();
    }
}
