#region

using System;

#endregion

namespace AvoidClaws.Services;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class InjectAttribute : Attribute { }