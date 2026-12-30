#region

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using AvoidClaws.Controllers;
using AvoidClaws.Events.Lifecycle;
using AvoidClaws.Networking.Data;
using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.World.Managers;

public partial class ControllerManager
    : Node,
      IService
{
    [Inject]
    protected CoreGame Core { get; } = null!;

    [Export]
    private Node _controllersRoot = null!;

    private readonly Dictionary<KableId, IController> _spawnedControllers = new Dictionary<KableId, IController>();
    private          ReadOnlyCollection<IController>? _spawnedControllersSnapshot;
    public           ReadOnlyCollection<IController>  SpawnedControllers => _spawnedControllersSnapshot ??= _spawnedControllers.Values.ToList().AsReadOnly();

    private readonly ControllerSpawnedEvent _controllerSpawnedEventReusable = new ControllerSpawnedEvent();

    internal void HandleIncomingController(IController controller)
    {
        if (controller is not Node nodeObject)
            throw new ArgumentException("Controller is not of type 'Node'");

        nodeObject.Reparent(_controllersRoot);
        _spawnedControllers.TryAdd(controller.KableId, controller);
        _spawnedControllersSnapshot                = null;
        _controllerSpawnedEventReusable.Controller = controller;
        Core.EventBus.Publish(_controllerSpawnedEventReusable);
    }

    internal void HandleOutgoingController(IController controller, uint tick)
    {
        _spawnedControllers.Remove(controller.KableId);
        _spawnedControllersSnapshot = null;
    }

    public IController? GetById(KableId kableId) => _spawnedControllers.GetValueOrDefault(kableId);

    public bool CheckExists(KableId kableId) => _spawnedControllers.ContainsKey(kableId);

    public bool CheckExists(uint rawKableId) => CheckExists(new KableId(rawKableId));
}