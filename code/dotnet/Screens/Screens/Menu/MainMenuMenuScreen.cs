#region

using Godot;

#endregion

namespace AvoidClaws.code.dotnet.Screens.Screens.Menu;

public partial class MainMenuMenuScreen : BasicMenuScreen
{
    private void HandleJoinButtonClicked()
    {
        Core.Screens.HideAll();
        Core.Screens.Layers.ScreensLayer.Show();
        Core.Screens.Handles.JoinGameScreenHandle.Show();
    }

    private void HandleHostButtonClicked()
    {
        Core.Screens.DisplayLoadingScreen();
        Core.Network.HostServer();
    }

    private void HandleOptionsButtonClicked()
    {
        // TODO: Add options screen
    }

    private void HandleQuitButtonClicked()
    {
        GD.Print("Quitting game by request...");
        GetTree().Quit();
    }
}