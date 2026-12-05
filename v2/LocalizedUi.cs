using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Phainon
{
    internal static class LocalizedUi
    {
        private sealed class Binding { internal string Source; internal bool Writing; }
        private static readonly ConditionalWeakTable<DependencyObject, System.Collections.Generic.Dictionary<DependencyProperty, Binding>> bindings = new();
        private static readonly ConditionalWeakTable<ContentControl, object> contents = new();
        internal static void Bind(DependencyObject owner, DependencyProperty property)
        {
            var map = bindings.GetOrCreateValue(owner);
            if (!map.TryGetValue(property, out var binding))
            {
                binding = new Binding { Source = owner.GetValue(property) as string }; map[property] = binding;
                owner.RegisterPropertyChangedCallback(property, (current, changed) =>
                {
                    if (binding.Writing) return; binding.Source = current.GetValue(changed) as string; Set();
                });
            }
            Set();
            void Set() { string text = L10n.T(binding.Source); if (!Equals(owner.GetValue(property), text)) { binding.Writing = true; try { owner.SetValue(property, text); } finally { binding.Writing = false; } } }
        }
        internal static void Apply(DependencyObject element)
        {
            if (element is FrameworkElement view)
            {
                view.Language = L10n.Language;
                if (!string.IsNullOrEmpty(Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(view))) Bind(view, Microsoft.UI.Xaml.Automation.AutomationProperties.NameProperty);
                if (ToolTipService.GetToolTip(view) is string) Bind(view, ToolTipService.ToolTipProperty);
            }
            if (element is TextBlock text && !text.Text.Any(c => c >= '\uE000' && c <= '\uF8FF')) { Bind(text, TextBlock.TextProperty); text.FontFamily = new FontFamily(L10n.Font); }
            if (element is TextBox input) Bind(input, TextBox.PlaceholderTextProperty);
            if (element is AutoSuggestBox search) Bind(search, AutoSuggestBox.PlaceholderTextProperty);
            if (element is CalendarDatePicker date) Bind(date, CalendarDatePicker.PlaceholderTextProperty);
            if (element is ComboBox choice) Bind(choice, ComboBox.PlaceholderTextProperty);
            if (element is InfoBar notice) { Bind(notice, InfoBar.MessageProperty); Bind(notice, InfoBar.TitleProperty); }
            if (element is ContentDialog dialog) { Bind(dialog, ContentDialog.PrimaryButtonTextProperty); Bind(dialog, ContentDialog.SecondaryButtonTextProperty); Bind(dialog, ContentDialog.CloseButtonTextProperty); }
            if (element is ContentControl content)
            {
                if (content.Content is string textValue) content.Content = L10n.T(textValue);
                if (!contents.TryGetValue(content, out _))
                {
                    contents.Add(content, new object()); bool updating = false;
                    content.RegisterPropertyChangedCallback(ContentControl.ContentProperty, (owner, property) =>
                    { if (updating || owner.GetValue(property) is not string value) return; string translated = L10n.T(value); if (translated == value) return; updating = true; try { owner.SetValue(property, translated); } finally { updating = false; } });
                }
            }
            if (element is ContentDialog titled && titled.Title is string title) titled.Title = L10n.T(title);
            if (element is MenuFlyoutItem item) Bind(item, MenuFlyoutItem.TextProperty);
            if (element is ComboBox combo && combo.ItemTemplate == null && string.IsNullOrEmpty(combo.DisplayMemberPath) && combo.Items.Cast<object>().All(v => v is not FrameworkElement))
            {
                Application.Current.Resources["LocalizedString"] = new LocalizedStringConverter();
                combo.ItemTemplate = (DataTemplate)XamlReader.Load("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{Binding Converter={StaticResource LocalizedString}}' FontSize='" + combo.FontSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + "' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/></DataTemplate>");
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) Apply(VisualTreeHelper.GetChild(element, i));
        }
    }
    public sealed class LocalizedStringConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language) => L10n.T(value?.ToString() ?? "");
        public object ConvertBack(object value, Type type, object parameter, string language) => value;
    }
}
