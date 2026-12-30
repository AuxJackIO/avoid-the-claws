#region

using System;

#endregion

namespace AvoidClaws.Util.Exceptions;

/// <summary> There are multiple objects that flow into the same procedural point </summary>
public class ProceduralCollisionException(string message = "") : Exception(message) { }