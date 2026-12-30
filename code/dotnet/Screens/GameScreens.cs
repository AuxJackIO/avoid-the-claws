#region

using AvoidClaws.Services;
using Godot;

#endregion

namespace AvoidClaws.Screens;

public partial class GameScreens
    : Node,
      IService
{
    [Export]
    public GameScreenLayers Layers { get; private set; } = null!;

    [Export]
    public GameScreenHandles Handles { get; private set; } = null!;

    public void HideAll()
    {
        Layers.HideAll();
        Handles.HideAll();
    }

    public void DisplayMainMenuScreen()
    {
        HideAll();
        Layers.ScreensLayer.Show();
        Handles.MainMenuScreenHandle.Show();
    }

    public void DisplayMainOptionsScreen()
    {
        HideAll();
        Layers.ScreensLayer.Show();
        Handles.OptionsScreenHandle.Show();
    }

    public void DisplayLoadingScreen()
    {
        HideAll();
        Handles.LoadingScreenHandle.Show();
    }
}