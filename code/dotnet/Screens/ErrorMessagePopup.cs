using AvoidClaws.code.dotnet.Data;
using AvoidClaws.code.dotnet.Services;
using Godot;
using Microsoft.Extensions.Logging;

namespace AvoidClaws.code.dotnet.Screens;

public partial class ErrorMessagePopup : Control
{
    [Inject]
    public CoreGame Core { get; private set; } = null!;

    [Inject]
    protected ILogger Log { get; private set; } = null!;

    [Export]
    protected Label? ErrorMessageLabel;

    public override void _Ready()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }



    private ErrorMessage? _messageToShow;
    public override void _Process(double delta)
    {
        base._Process(delta);

        _messageToShow = Core.DisplayedErrorMessages.Count > 0 ? Core.DisplayedErrorMessages[0] : null;

        SetErrorMessage(_messageToShow);
    }

    private void SetErrorMessage(ErrorMessage? msg)
    {
        SetErrorMessage(msg?.Message, msg?.SecondsRemaining ?? 0f);
    }

    private void SetErrorMessage(string? errorMessage, float messageTimeout = 10.0f)
    {
        if (string.IsNullOrEmpty(errorMessage) || Mathf.IsZeroApprox(messageTimeout))
        {
            ErrorMessageLabel?.Text = string.Empty;
            Visible = false;
        }
        else
        {
            ErrorMessageLabel?.Text = errorMessage;
            Visible = true;
        }
    }
}