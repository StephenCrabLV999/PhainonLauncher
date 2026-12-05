using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MonthCalendar = System.Windows.Controls.Calendar;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private sealed class WishMonthPicker
        {
            private readonly MonthCalendar calendar;
            private readonly Popup popup;
            private readonly string label;
            public readonly Button Button;
            public DateTime? Month { get; private set; }
            public DateTime Suggested = DateTime.Today;
            public Action Changed;

            public WishMonthPicker(MainWindow owner, string label)
            {
                this.label = label;
                Button = Action(label, null, (s, e) => Open());
                Button.Width = 90;
                Button.MinHeight = 0;
                Button.Height = 29;
                Button.Padding = new Thickness(6, 0, 6, 0);
                Button.Margin = new Thickness(0, 0, 8, 4);
                Button.Content = label + " ▾";
                calendar = new MonthCalendar { DisplayMode = CalendarMode.Year, SelectionMode = CalendarSelectionMode.None,
                    Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN") };
                AutomationProperties.SetName(calendar, label + "日历");
                popup = new Popup { PlacementTarget = Button, Placement = PlacementMode.Bottom,
                    AllowsTransparency = true, StaysOpen = false };
                var panel = new StackPanel();
                panel.Children.Add(calendar);
                var clear = Action("清除月份", null, (s, e) => Commit(null));
                clear.Margin = new Thickness(0, 5, 0, 0);
                panel.Children.Add(clear);
                popup.Child = owner.PanelBox(panel, 7);
                calendar.DisplayModeChanged += (s, e) =>
                {
                    if (popup.IsOpen && e.OldMode == CalendarMode.Year && e.NewMode == CalendarMode.Month)
                        Commit(calendar.DisplayDate);
                };
                panel.PreviewKeyDown += (s, e) =>
                {
                    if (e.Key != System.Windows.Input.Key.Escape) return;
                    popup.IsOpen = false;
                    Button.Focus();
                    e.Handled = true;
                };
                Button.Unloaded += (s, e) => popup.IsOpen = false;
            }

            private void Open()
            {
                calendar.DisplayDate = Month ?? Suggested;
                calendar.DisplayMode = CalendarMode.Year;
                popup.IsOpen = true;
                calendar.Focus();
            }

            private void Commit(DateTime? date)
            {
                SetMonth(date);
                popup.IsOpen = false;
                Button.Focus();
                if (Changed != null) Changed();
            }

            public void SetMonth(DateTime? date)
            {
                Month = date.HasValue ? (DateTime?)new DateTime(date.Value.Year, date.Value.Month, 1) : null;
                Button.Content = (Month.HasValue ? Month.Value.ToString("yyyy-MM", CultureInfo.InvariantCulture) : label) + " ▾";
            }
        }
    }
}
