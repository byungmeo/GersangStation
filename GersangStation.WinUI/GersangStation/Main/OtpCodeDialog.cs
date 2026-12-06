using GersangStation.Controls;
using GersangStation.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace GersangStation.Main;

internal sealed partial class OtpCodeDialog : AppContentDialog
{
    private const int CodeLength = 8;
    private readonly OtpBox _input = new() { Length = CodeLength };
    private readonly TextBlock _error = new()
    {
        Visibility = Visibility.Collapsed,
        TextWrapping = TextWrapping.Wrap
    };

    public OtpCodeDialog()
    {
        var instruction = new TextBlock { Text = $"OTP 코드 {CodeLength}자리를 입력해주세요." };
        AutomationProperties.SetName(_input, instruction.Text);
        AutomationProperties.SetAutomationId(_input, "OtpCodeInput");
        AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Polite);

        Title = "거상 OTP 인증번호";
        Content = new StackPanel { Spacing = 12, Children = { instruction, _input, _error } };
        PrimaryButtonText = "확인";
        SecondaryButtonText = "직접 입력";
        CloseButtonText = "취소";
        DefaultButton = ContentDialogButton.Primary;

        Opened += (_, _) => _input.FocusInput();
        PrimaryButtonClick += (_, e) =>
        {
            if (!_input.IsComplete)
            {
                e.Cancel = true;
                ShowError($"OTP 코드는 {CodeLength}자리입니다.");
                _input.FocusInput();
            }
        };
        _input.InputRejected += (_, _) => ShowError($"OTP 코드를 숫자 {CodeLength}자리 이내로 입력해주세요.");
        _input.CodeChanged += (_, _) =>
        {
            _input.ValidationState = OtpBoxValidationState.Normal;
            _error.Visibility = Visibility.Collapsed;
        };
    }

    public string Code => _input.Code;

    private void ShowError(string message)
    {
        _input.ValidationState = OtpBoxValidationState.Error;
        _error.Text = message;
        _error.Visibility = Visibility.Visible;
        FrameworkElementAutomationPeer.CreatePeerForElement(_error)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
