#region

using System.Collections.Generic;
using AvoidClaws.Actors;
using AvoidClaws.Glue;

#endregion

namespace AvoidClaws.Controllers;

/// <summary>
///     Serves as an API for inputs(either player inputs or NPC/AI inputs) that are forwarded onto any actors
///     that controller is attached to. 
/// </summary>
public interface IController : IGameObject
{
    /// <summary>
    ///     Attaches this controller to a provided GameActor
    /// </summary>
    public void Attach(IActor actor);
    /// <summary>
    ///     Detaches this controller from the provided GameActor
    /// </summary>
    public void Detach(IActor actor);

    /// <summary>
    ///     List of all <see cref="IActor"/> this controller is attached to.
    /// </summary>
    public IReadOnlyList<IActor>? GetAttachments();

    /// <summary>
    ///     Called instead of <see cref="IGameObject.HandleNetTick" /> while re-simulating ticks during network reconciliation
    /// </summary>
    public void HandleReconciliationTick(uint tick);
}