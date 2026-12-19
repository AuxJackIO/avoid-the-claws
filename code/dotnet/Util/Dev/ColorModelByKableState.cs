using AvoidClaws.Actors;
using AvoidClaws.Networking.Data;
using AvoidClaws.Services;
using Godot;

namespace AvoidClaws.Util.Dev;

public partial class ColorModelByKableState : MeshInstance3D
{
    [Inject]
    public CoreGame Core { get; } = null!;
    
    [Export]
    private GameActor? _myRootGameObject;
    
    [Export]
    private Material? _serverMarkerMat;
    [Export]
    private Material? _clientMarkerMat;
    [Export]
    private Material? _remoteMarkerMat;

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_myRootGameObject is null)
            return;
        
        if(_myRootGameObject.AuthorityConnectionId == KableConnectionId.Server)
            MaterialOverride = _serverMarkerMat;
        else if(_myRootGameObject.AuthorityConnectionId == Core.Network.MyConnectionId)
            MaterialOverride = _clientMarkerMat;
        else
            MaterialOverride = _remoteMarkerMat;
    }
}