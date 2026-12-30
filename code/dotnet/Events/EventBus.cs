#region

using System;
using System.Collections.Generic;
using AvoidClaws.Services;
using AvoidClaws.Util;
using Godot;

#endregion

namespace AvoidClaws.Events;

public partial class EventBus
    : Node,
      IService
{
    private readonly Dictionary<ulong, List<WeakAction>> _handlers = new Dictionary<ulong, List<WeakAction>>();

    public void Subscribe<T>(object subscriber, Action<T> handler) where T : GameEvent
    {
        ulong hash = HashHelper.FastHash<T>();
        if (!_handlers.ContainsKey(hash))
            _handlers[hash] = new List<WeakAction>();

        _handlers[hash].Add(new WeakAction(subscriber, handler));
    }

    public void Unsubscribe<T>(object subscriber, Action<T> handler) where T : GameEvent
    {
        ulong hash = HashHelper.FastHash<T>();
        if (!_handlers.ContainsKey(hash))
            return;

        _handlers[hash].RemoveAll(x => x.IsFrom(subscriber));
    }

    public void Publish<T>(T @event) where T : GameEvent
    {
        @event.ResetCancelled();

        ulong hash = HashHelper.FastHash<T>();
        if (!_handlers.TryGetValue(hash, out List<WeakAction>? actionsList))
            return;

        actionsList.RemoveAll(x => !x.IsAlive);

        actionsList.ForEach(x => x.Invoke(@event));
    }
}