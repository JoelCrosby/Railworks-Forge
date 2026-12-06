using System;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Xaml.Interactivity;

using LucideAvalonia.Enum;

using RailworksForge.Views.Components;

namespace RailworksForge.Behaviours;

public class AutoCompleteBehaviour : Behavior<AutoCompleteBox>
{
    private AutoCompleteFilterMode? _filterModeBeforeShowAll;

    protected override void OnAttached()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.KeyUp += OnKeyUp;
            AssociatedObject.DropDownOpening += DropDownOpening;
            AssociatedObject.GotFocus += OnGotFocus;
            AssociatedObject.PointerReleased += PointerReleased;
            AssociatedObject.DropDownClosed += DropDownClosed;

            Task.Delay(500).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Invoke(CreateDropdownButton));
        }

        base.OnAttached();
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.KeyUp -= OnKeyUp;
            AssociatedObject.DropDownOpening -= DropDownOpening;
            AssociatedObject.GotFocus -= OnGotFocus;
            AssociatedObject.PointerReleased -= PointerReleased;
            AssociatedObject.DropDownClosed -= DropDownClosed;
        }

        base.OnDetaching();
    }

    // have to use KeyUp as AutoCompleteBox eats some of the KeyDown events
    private void OnKeyUp(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key is Avalonia.Input.Key.Down or Avalonia.Input.Key.F4)
        {
            if (string.IsNullOrEmpty(AssociatedObject?.Text))
            {
                ShowDropdown();
            }
        }
    }

    private void DropDownOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        var prop = typeof(AutoCompleteBox).GetProperty("TextBox", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var tb = (TextBox?)prop?.GetValue(AssociatedObject);

        if (tb is not null && tb.IsReadOnly)
        {
            e.Cancel = true;
        }
    }

    private void PointerReleased(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        if (string.IsNullOrEmpty(AssociatedObject?.Text))
        {
            ShowDropdown();
        }
    }

    private void ShowDropdown()
    {
        if (AssociatedObject is null || AssociatedObject.IsDropDownOpen) return;

        var autoCompleteBoxType = typeof(AutoCompleteBox);

        autoCompleteBoxType.GetMethod("PopulateDropDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(AssociatedObject, [AssociatedObject, EventArgs.Empty]);
        autoCompleteBoxType.GetMethod("OpeningDropDown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(AssociatedObject, [false]);

        if (AssociatedObject.IsDropDownOpen) return;

        // We *must* set the field and not the property as we need to avoid the changed event being raised (which prevents the dropdown opening).
        var ipc = autoCompleteBoxType.GetField("_ignorePropertyChange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        if ((bool?) ipc?.GetValue(AssociatedObject) == false)
        {
            ipc.SetValue(AssociatedObject, true);
        }

        AssociatedObject.SetCurrentValue(AutoCompleteBox.IsDropDownOpenProperty, true);
    }

    private void CreateDropdownButton()
    {
        if (AssociatedObject is null) return;

        var prop = typeof(AutoCompleteBox).GetProperty("TextBox", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var tb = (TextBox?)prop?.GetValue(AssociatedObject);

        if (tb is null || tb.InnerRightContent is Button)
        {
            return;
        }

        var btn = new Button
        {
            Content = new LucideIcon { Icon = LucideIconNames.ChevronDown },
            ClickMode = ClickMode.Press,
        };

        btn.Classes.Add("ghost");
        btn.Classes.Add("dropdown-toggle");

        btn.Click += (_, _) => ShowAllItems();

        tb.InnerRightContent = btn;
    }

    // Clearing the text to show every item would also clear the bound SelectedItem, so filtering is switched
    // off while the dropdown is open instead.
    private void ShowAllItems()
    {
        if (AssociatedObject is null)
        {
            return;
        }

        _filterModeBeforeShowAll ??= AssociatedObject.FilterMode;
        AssociatedObject.FilterMode = AutoCompleteFilterMode.None;

        ShowDropdown();

        if (!AssociatedObject.IsDropDownOpen)
        {
            RestoreFilterMode();
        }
    }

    private void DropDownClosed(object? sender, EventArgs e)
    {
        RestoreFilterMode();
    }

    private void RestoreFilterMode()
    {
        if (AssociatedObject is null || _filterModeBeforeShowAll is not { } filterMode)
        {
            return;
        }

        AssociatedObject.FilterMode = filterMode;
        _filterModeBeforeShowAll = null;
    }

    private void OnGotFocus(object? sender, RoutedEventArgs e)
    {
        if (AssociatedObject != null)
        {
            CreateDropdownButton();
        }
    }
}
