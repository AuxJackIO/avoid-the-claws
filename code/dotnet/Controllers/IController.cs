#region

using System.Collections.Generic;
using AvoidClaws.Actors;
using AvoidClaws.Glue;

#endregion

namespace AvoidClaws.Controllers;

public interface IController : IGameObject
{
    public void Attach(IActor actor);
    public void Detach(IActor actor);

    public IReadOnlyList<IActor>? GetAttachments();

    /// <summary>
    ///     Called instead of <see cref="IGameObject.HandleNetTick" /> while re-simulating ticks during network reconciliation
    /// </summary>
    public void HandleReconciliationTick(uint tick);
}