#region

using System;
using System.Reflection;

#endregion

namespace AvoidClaws.Util;

public class WeakAction(object target, Delegate action)
{
    private readonly WeakReference _target = new WeakReference(target);
    private readonly MethodInfo    _method = action.Method;

    public bool IsAlive => _target.IsAlive;

    public void Invoke(object eventData)
    {
        object? target = _target.Target;
        if (target != null)
            _method.Invoke(target, [eventData]);
    }

    public bool IsFrom(object target) => target.Equals(_target.Target);
}