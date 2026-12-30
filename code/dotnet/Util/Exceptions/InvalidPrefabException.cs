#region

using System;

#endregion

namespace AvoidClaws.Util.Exceptions;

public class InvalidPrefabException(string message = "") : ArgumentException(message) { }