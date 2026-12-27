using AvoidClaws.Data.State;
using Godot;

namespace AvoidClaws.Screens;

public partial class GameScreenHandles : Node
{
    [Export]
    public Control MainMenuScreenHandle { get; private set; } = null!;

    [Export]
    public Control OptionsScreenHandle { get; private set; } = null!;

    [Export]
    public Control JoinGameScreenHandle { get; private set; } = null!;

    [Export]
    public Control LoadingScreenHandle { get; private set; } = null!;

    public void HideAll()
    {
        MainMenuScreenHandle.Hide();
        OptionsScreenHandle.Hide();
        JoinGameScreenHandle.Hide();
        LoadingScreenHandle.Hide();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        base._UnhandledInput(@event);
        if (Input.IsActionJustPressedByEvent("pause_game", @event))
        {
            Input.MouseMode = Input.MouseMode == Input.MouseModeEnum.Captured ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        }
    }
}