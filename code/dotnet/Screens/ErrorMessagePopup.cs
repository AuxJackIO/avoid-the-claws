#region

using AvoidClaws.Data;
using AvoidClaws.Services;
using Godot;
using Microsoft.Extensions.Logging;

#endregion

namespace AvoidClaws.Screens;

public partial class ErrorMessagePopup : Control
{
    [Inject]
    public CoreGame Core { get; private set; } = null!;

    [Inject]
    protected ILogger Log { get; private set; } = null!;

    [Export]
    protected Label? ErrorMessageLabel;

    public override void _Ready() { }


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

    private void SetErrorMessage(string? errorMessage, float messageTimeout)
    {
        if (string.IsNullOrEmpty(errorMessage) || Mathf.IsZeroApprox(messageTimeout))
        {
            ErrorMessageLabel?.Text = string.Empty;
            Visible                 = false;
        }
        else
        {
            ErrorMessageLabel?.Text = errorMessage;
            Visible                 = true;
        }
    }

    private void CloseButtonPressed()
    {
        if (Core.DisplayedErrorMessages.Count > 0)
            Core.DisplayedErrorMessages[0].SecondsRemaining = 0f;
    }
}