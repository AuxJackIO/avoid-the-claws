using System;

namespace AvoidClaws.Util.Exceptions;

public class InvalidPrefabException(string message = "") : ArgumentException(message)
{
    
}