using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Fasetto.Word
{
    /// <summary>
    /// Interaction logic for HierarchyItemSelectionControl.xaml
    /// </summary>
    public partial class HierarchyItemSelectionControl : UserControl
    {
        #region Dependency Properties

        /// <summary>
        /// The label width of the control
        /// </summary>
        /// <summary>
        /// The label width of the control
        /// </summary>
        public GridLength LabelWidth
        {
            get => (GridLength)GetValue(LabelWidthProperty);
            set => SetValue(LabelWidthProperty, value);
        }

        public static readonly DependencyProperty LabelWidthProperty =
            DependencyProperty.Register(
                nameof(LabelWidth),
                typeof(GridLength),
                typeof(HierarchyItemSelectionControl),
                new PropertyMetadata(GridLength.Auto, LabelWidthChangedCallback));

        /// <summary>
        /// Optional selection state driven by a parent or sequence coordinator.
        /// When null, the control falls back to mouse-over state.
        /// </summary>
        public bool? IsSelected
        {
            get => (bool?)GetValue(IsSelectedProperty);
            set => SetValue(IsSelectedProperty, value);
        }

        public static readonly DependencyProperty IsSelectedProperty =
            DependencyProperty.Register(
                nameof(IsSelected),
                typeof(bool?),
                typeof(HierarchyItemSelectionControl),
                new PropertyMetadata(null, OnSelectionStateChanged));

        /// <summary>
        /// Resolved active state used by visual triggers: explicit IsSelected when set,
        /// otherwise IsMouseOver when IsSelected is null.
        /// </summary>
        public bool IsEffectivelySelected
        {
            get => (bool)GetValue(IsEffectivelySelectedProperty);
            private set => SetValue(IsEffectivelySelectedPropertyKey, value);
        }

        private static readonly DependencyPropertyKey IsEffectivelySelectedPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(IsEffectivelySelected),
                typeof(bool),
                typeof(HierarchyItemSelectionControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty IsEffectivelySelectedProperty =
            IsEffectivelySelectedPropertyKey.DependencyProperty; public HierarchyItemSelectionViewModel mHISVM;

        #endregion

        #region Constructor

        /// <summary>
        /// Default constructor
        /// </summary>
        public HierarchyItemSelectionControl()
        {

            InitializeComponent();

            var mouseOverDescriptor = DependencyPropertyDescriptor.FromProperty(
                   UIElement.IsMouseOverProperty,
                   typeof(HierarchyItemSelectionControl));
            mouseOverDescriptor?.AddValueChanged(this, OnIsMouseOverChanged);

            UpdateEffectiveSelection();
        }

        #endregion

        #region Dependency Callbacks & Hover Handling

        private static void OnSelectionStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is HierarchyItemSelectionControl control)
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
            IsEffectivelySelected = IsSelected ?? IsMouseOver;
        }
        /// <summary>
        /// Called when the label width has changed
        /// </summary>
        /// <param name="d"></param>
        /// <param name="e"></param>
        public static void LabelWidthChangedCallback(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            try
            {
                // Set the column definition width to the new value
                (d as HierarchyItemSelectionControl).LabelColumnDefinition.Width = (GridLength)e.NewValue;
            }

            // Making ex available for developer on break
#pragma warning disable CS0168
            catch (Exception ex)
#pragma warning restore CS0168
            {
                // Make developer aware of potential issue
                Debugger.Break();

                (d as HierarchyItemSelectionControl).LabelColumnDefinition.Width = GridLength.Auto;
            }
        }

        #endregion

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {

        }
    }
}
