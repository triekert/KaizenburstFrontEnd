using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Fasetto.Word
{
    public partial class InputFrameControl : UserControl
    {
        public object Content
        {
            get => GetValue(ContentProperty);
            set => SetValue(ContentProperty, value);
        }

        public static readonly DependencyProperty ContentProperty =
            DependencyProperty.Register(
                nameof(Content),
                typeof(object),
                typeof(InputFrameControl),
                new PropertyMetadata(null));

        public GridLength LabelWidth
        {
            get => (GridLength)GetValue(LabelWidthProperty);
            set => SetValue(LabelWidthProperty, value);
        }

        public static readonly DependencyProperty LabelWidthProperty =
            DependencyProperty.Register(
                nameof(LabelWidth),
                typeof(GridLength),
                typeof(InputFrameControl),
                new PropertyMetadata(GridLength.Auto, OnLabelWidthChanged));

        public bool? IsSelected
        {
            get => (bool?)GetValue(IsSelectedProperty);
            set => SetValue(IsSelectedProperty, value);
        }

        public static readonly DependencyProperty IsSelectedProperty =
            DependencyProperty.Register(
                nameof(IsSelected),
                typeof(bool?),
                typeof(InputFrameControl),
                new PropertyMetadata(null, OnSelectionStateChanged));

        public bool IsEffectivelySelected
        {
            get => (bool)GetValue(IsEffectivelySelectedProperty);
            private set => SetValue(IsEffectivelySelectedPropertyKey, value);
        }

        private static readonly DependencyPropertyKey IsEffectivelySelectedPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(IsEffectivelySelected),
                typeof(bool),
                typeof(InputFrameControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty IsEffectivelySelectedProperty =
            IsEffectivelySelectedPropertyKey.DependencyProperty;

        public InputFrameControl()
        {
            InitializeComponent();

            var mouseOverDescriptor = DependencyPropertyDescriptor.FromProperty(
                UIElement.IsMouseOverProperty,
                typeof(InputFrameControl));
            mouseOverDescriptor?.AddValueChanged(this, OnIsMouseOverChanged);

            UpdateEffectiveSelection();
        }

        private static void OnSelectionStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is InputFrameControl control)
            {
                control.UpdateEffectiveSelection();
            }
        }

        private void OnIsMouseOverChanged(object? sender, EventArgs e)
        {
            UpdateEffectiveSelection();
        }

        private void UpdateEffectiveSelection()
        {
            if (IsSelectedProperty == null)
                return;

            IsEffectivelySelected = IsSelected ?? IsMouseOver;
        }

        private static void OnLabelWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not InputFrameControl control)
                return;

            try
            {
                control.LabelColumnDefinition.Width = (GridLength)e.NewValue;
            }
#pragma warning disable CS0168
            catch (Exception ex)
#pragma warning restore CS0168
            {
                Debugger.Break();
                control.LabelColumnDefinition.Width = GridLength.Auto;
            }
        }
    }
}