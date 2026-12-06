using GersangStation.Diagnostics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace GersangStation.Controls;

public enum OtpBoxValidationState
{
    Normal,
    Success,
    Error
}

/// <summary>Uses a single text field to edit a numeric code and displays its digits in separate slots.</summary>
public sealed partial class OtpBox : UserControl
{
    private const double SlotWidth = 44;

    public OtpBox()
    {
        InitializeComponent();
        InputTextBox.MaxLength = Length;
        InputTextBox.AddHandler(TappedEvent, new TappedEventHandler(OnInputTapped), handledEventsToo: true);
        IsEnabledChanged += (_, _) => UpdateSlots();
        RegisterPropertyChangedCallback(AutomationProperties.NameProperty, (_, _) => UpdateInputAutomation());
        RegisterPropertyChangedCallback(AutomationProperties.AutomationIdProperty, (_, _) => UpdateInputAutomation());
        RebuildSlots();
        UpdateInputAutomation();
        UpdateSlots();
    }

    public static readonly DependencyProperty LengthProperty = DependencyProperty.Register(
        nameof(Length), typeof(int), typeof(OtpBox), new PropertyMetadata(6, OnLengthChanged));

    public int Length
    {
        get => (int)GetValue(LengthProperty);
        set => SetValue(LengthProperty, value);
    }

    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
        nameof(Code), typeof(string), typeof(OtpBox), new PropertyMetadata(string.Empty, OnCodeChanged));

    public string Code
    {
        get => (string)GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    public static readonly DependencyProperty ValidationStateProperty = DependencyProperty.Register(
        nameof(ValidationState), typeof(OtpBoxValidationState), typeof(OtpBox),
        new PropertyMetadata(OtpBoxValidationState.Normal, (d, _) => ((OtpBox)d).UpdateSlots()));

    public OtpBoxValidationState ValidationState
    {
        get => (OtpBoxValidationState)GetValue(ValidationStateProperty);
        set => SetValue(ValidationStateProperty, value);
    }

    public bool IsComplete => Code.Length == Length;

    public event EventHandler? CodeChanged;
    public event EventHandler? Completed;
    public event EventHandler? InputRejected;

    public bool FocusInput() => InputTextBox.Focus(FocusState.Programmatic);

    private static void OnLengthChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var box = (OtpBox)sender;
        if (box.Length < 1)
        {
            box.SetValue(LengthProperty, 1);
            return;
        }

        box.InputTextBox.MaxLength = box.Length;
        box.RebuildSlots();

        if (box.Code.Length > box.Length)
            box.SetValue(CodeProperty, box.Code[..box.Length]);
        else
            box.UpdateSlots();
    }

    private static void OnCodeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var box = (OtpBox)sender;
        string value = (string?)e.NewValue ?? string.Empty;
        string normalized = string.Concat(value.Where(char.IsAsciiDigit).Take(box.Length));
        if (!string.Equals((string?)e.NewValue, normalized, StringComparison.Ordinal))
        {
            box.SetValue(CodeProperty, normalized);
            return;
        }

        if (box.InputTextBox.Text != normalized)
        {
            box.InputTextBox.Text = normalized;
            box.InputTextBox.Select(normalized.Length, 0);
        }

        box.UpdateSlots();
        box.CodeChanged?.Invoke(box, EventArgs.Empty);
        if (box.IsComplete && box.Code == normalized)
            box.Completed?.Invoke(box, EventArgs.Empty);
    }

    private void RebuildSlots()
    {
        SlotsGrid.Children.Clear();
        SlotsGrid.ColumnDefinitions.Clear();
        SlotsGrid.Width = SlotWidth * Length + SlotsGrid.ColumnSpacing * (Length - 1);
        Style style = (Style)SlotsGrid.Resources["OtpBoxSlotStyle"];
        for (int i = 0; i < Length; i++)
        {
            SlotsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var slot = new ContentControl { Style = style };
            Grid.SetColumn(slot, i);
            SlotsGrid.Children.Add(slot);
            slot.ApplyTemplate();
        }
    }

    private void UpdateInputAutomation()
    {
        string name = AutomationProperties.GetName(this);
        AutomationProperties.SetName(InputTextBox, string.IsNullOrEmpty(name) ? "인증번호" : name);
        AutomationProperties.SetAutomationId(InputTextBox, AutomationProperties.GetAutomationId(this));
    }

    private void UpdateSlots()
    {
        int start = InputTextBox.SelectionStart;
        int selectionLength = InputTextBox.SelectionLength;
        bool focused = InputTextBox.FocusState != FocusState.Unfocused;
        string value = Code;
        for (int i = 0; i < SlotsGrid.Children.Count; i++)
        {
            var slot = (ContentControl)SlotsGrid.Children[i];
            slot.Content = i < value.Length ? value[i].ToString() : string.Empty;

            string focusState = "Unfocused";
            if (IsEnabled && focused)
            {
                if (selectionLength > 0 && i >= start && i - start < selectionLength)
                    focusState = "Selected";
                else if (selectionLength == 0 && i == Math.Min(start, Length - 1))
                    focusState = "Focused";
            }

            string state = !IsEnabled ? "Disabled" : ValidationState switch
            {
                OtpBoxValidationState.Success => "Success",
                OtpBoxValidationState.Error => "Error",
                _ => "Normal"
            };
            VisualStateManager.GoToState(slot, focusState, useTransitions: false);
            VisualStateManager.GoToState(slot, state, useTransitions: false);
        }
    }

    private void OnBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs e)
    {
        if (e.NewText.Any(c => !char.IsAsciiDigit(c)))
        {
            e.Cancel = true;
            InputRejected?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnInputTextChanged(object sender, TextChangedEventArgs e)
    {
        var input = (TextBox)sender;
        if (input.Text == Code)
            return;

        bool enteredDigit = input.Text.Length >= Code.Length;
        SetValue(CodeProperty, input.Text);

        // After replacing a digit, select the following digit so another keystroke can replace it.
        if (enteredDigit && input.FocusState != FocusState.Unfocused && input.SelectionLength == 0
            && input.SelectionStart < input.Text.Length)
            input.Select(input.SelectionStart, 1);
    }

    private void OnInputStateChanged(object sender, RoutedEventArgs e) => UpdateSlots();

    private void OnInputPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Left or VirtualKey.Right)
            || IsKeyDown(VirtualKey.Shift) || IsKeyDown(VirtualKey.Control) || IsKeyDown(VirtualKey.Menu))
            return;

        var input = (TextBox)sender;
        int next = e.Key == VirtualKey.Left
            ? input.SelectionStart - 1
            : input.SelectionStart + Math.Max(1, input.SelectionLength);
        SelectSlot(input, next);
        e.Handled = true;
    }

    private static bool IsKeyDown(VirtualKey key)
        => (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) != 0;

    private void OnInputTapped(object sender, TappedRoutedEventArgs e)
    {
        if (SlotsGrid.ActualWidth <= 0)
            return;

        double stride = (SlotsGrid.ActualWidth + SlotsGrid.ColumnSpacing) / Length;
        int index = (int)(e.GetPosition(SlotsGrid).X / stride);
        SelectSlot((TextBox)sender, index);
    }

    private static void SelectSlot(TextBox input, int index)
    {
        int position = Math.Clamp(index, 0, input.Text.Length);
        input.Select(position, position < input.Text.Length ? 1 : 0);
    }

    private void OnInputPaste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        PasteAsync().FireAndForgetHandled("OtpBox.Paste");
    }

    private async Task PasteAsync()
    {
        TextBox input = InputTextBox;
        string previous = input.Text;
        int start = input.SelectionStart;
        int selected = input.SelectionLength;
        int length = Length;
        var clipboard = Clipboard.GetContent();
        if (!clipboard.Contains(StandardDataFormats.Text))
            return;

        string text = await clipboard.GetTextAsync();
        if (!input.IsLoaded || !IsEnabled || Length != length
            || input.Text != previous || input.SelectionStart != start || input.SelectionLength != selected)
            return;

        string digits = string.Concat(text.Where(char.IsAsciiDigit));
        if (digits.Length == 0 || digits.Length > length
            || text.Any(c => !char.IsAsciiDigit(c) && !char.IsWhiteSpace(c) && c != '-'))
        {
            InputRejected?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (digits.Length == length)
        {
            input.SelectAll();
            start = 0;
        }
        else if (digits.Length <= length - start)
            input.Select(start, Math.Max(selected, Math.Min(digits.Length, previous.Length - start)));
        else
        {
            InputRejected?.Invoke(this, EventArgs.Empty);
            return;
        }

        input.SelectedText = digits;
        input.Select(start + digits.Length, 0);
    }
}
