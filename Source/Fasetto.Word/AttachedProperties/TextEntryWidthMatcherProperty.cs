using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Fasetto.Word
{
    /// <summary>
    /// Match the label width of all text entry controls inside this panel
    /// </summary>
    public class TextEntryWidthMatcherProperty : BaseAttachedProperty<TextEntryWidthMatcherProperty, bool>
    {
        public override void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is not Panel panel)
                return;

            // Call SetWidths initially (this also helps design time to work)
            SetWidths(panel);

            // Wait for panel to load
            RoutedEventHandler? onLoaded = null;
            onLoaded = (s, ee) =>
            {
                panel.Loaded -= onLoaded;

                SetWidths(panel);

                foreach (var child in panel.Children)
                {
                    if (!(child is TextEntryControl) &&
                        !(child is PasswordEntryControl) &&
                        !(child is HierarchyItemSelectionControl))
                        continue;

                    if (child is not FrameworkElement entryElement)
                        continue;

                    var label = FindLabelElement(entryElement);
                    if (label == null)
                        continue;

                    label.SizeChanged -= OnEntryLabelSizeChanged;
                    label.SizeChanged += OnEntryLabelSizeChanged;
                }
            };

            panel.Loaded += onLoaded;
        }

        /// <summary>
        /// Update all child text entry controls so their widths match the largest width of the group
        /// </summary>
        /// <param name="panel">The panel containing the text entry controls</param>
        private static void SetWidths(Panel panel)
        {
            var maxSize = 0d;

            foreach (var child in panel.Children)
            {
                if (!(child is TextEntryControl) &&
                    !(child is PasswordEntryControl) &&
                    !(child is HierarchyItemSelectionControl))
                    continue;

                if (child is not FrameworkElement entryElement)
                    continue;

                var label = FindLabelElement(entryElement);
                if (label == null)
                    continue;

                maxSize = Math.Max(maxSize, label.RenderSize.Width + label.Margin.Left + label.Margin.Right);
            }

            if (maxSize <= 0d)
                return;

            var gridLength = new GridLength(maxSize, GridUnitType.Pixel);

            foreach (var child in panel.Children)
            {
                if (child is TextEntryControl text)
                    text.LabelWidth = gridLength;
                else if (child is PasswordEntryControl pass)
                    pass.LabelWidth = gridLength;
            }
        }

        private static FrameworkElement? FindLabelElement(FrameworkElement container)
        {
            if (container is Control control)
                control.ApplyTemplate();

            if (container.FindName("Label") is FrameworkElement namedLabel)
                return namedLabel;

            return FindVisualChild<FrameworkElement>(
                container,
                el => string.Equals(el.Name, "Label", StringComparison.Ordinal));
        }

        private static void OnEntryLabelSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is not DependencyObject current)
                return;

            var panel = FindVisualParent<Panel>(current);
            if (panel != null)
                SetWidths(panel);
        }

        private static T? FindVisualChild<T>(DependencyObject parent, Func<T, bool>? predicate = null)
            where T : DependencyObject
        {
            var count = VisualTreeHelper.GetChildrenCount(parent);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typed && (predicate == null || predicate(typed)))
                    return typed;

                var descendant = FindVisualChild(child, predicate);
                if (descendant != null)
                    return descendant;
            }

            return null;
        }

        private static T? FindVisualParent<T>(DependencyObject? child)
            where T : DependencyObject
        {
            var current = child;
            while (current != null)
            {
                if (current is T match)
                    return match;

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }
    }
}