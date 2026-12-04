using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static Fasetto.Word.DI;
using static Fasetto.Word.ManageClassificationViewModel;

namespace Fasetto.Word
{
    /// <summary>
    /// Interaction logic for ManageClassificationControl.xaml
    /// </summary>
    public partial class ManageClassificationControl : UserControl
    {
        private List<FrameworkElement>? _orderedEntryControls;
        private int _activeEntryIndex = -1;

        /// <summary>
        /// This User Control is always linked to the popup component of the ApplicationViewModel
        /// </summary>
        public ManageClassificationControl()
        {
            DataContext = (ManageClassificationViewModel)ViewModelApplication.CurrentPopupViewModel;
            ViewModelApplication.ControlParameter1 = DataContext;
            InitializeComponent();

            Loaded += OnManageClassificationControlLoaded;
            IsVisibleChanged += OnManageClassificationControlIsVisibleChanged;
        }

        private void OnManageClassificationControlLoaded(object sender, RoutedEventArgs e)
        {
            _orderedEntryControls ??= BuildOrderedEntryControls();
            WireDateHoverEvents();
            EnsureKeyboardFocusScope();
            RootManageClassificationControl.PreviewMouseMove -= OnRootPreviewMouseMove;
            RootManageClassificationControl.PreviewMouseMove += OnRootPreviewMouseMove;
        }

        private void OnRootPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (dateTransaction == null)
                return;

            var pos = e.GetPosition(dateTransaction);
            if (pos.X >= 0 && pos.Y >= 0 && pos.X <= dateTransaction.ActualWidth && pos.Y <= dateTransaction.ActualHeight)
            {
                var srcFe = e.OriginalSource as FrameworkElement;
                Debug.WriteLine($"[RootMove over dateTransaction bounds] OriginalSource={srcFe?.Name ?? e.OriginalSource?.GetType().Name}, IsHitTestVisible={dateTransaction.IsHitTestVisible}, ActualSize=({dateTransaction.ActualWidth}x{dateTransaction.ActualHeight})");
            }
        }

        private void OnManageClassificationControlIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is true)
            {
                _orderedEntryControls ??= BuildOrderedEntryControls();
                WireDateHoverEvents();
                EnsureKeyboardFocusScope();
            }
        }
        private void EnsureKeyboardFocusScope()
        {
            if (!IsVisible || !IsEnabled)
                return;

            _ = Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Input,
                () =>
                {
                    if (IsKeyboardFocusWithin)
                        return;

                    Focusable = true;
                    var target = (IInputElement?)scrollViewer ?? this;
                    var scope = FocusManager.GetFocusScope(target as DependencyObject);
                    if (scope != null)
                        FocusManager.SetFocusedElement(scope, target);

                    Keyboard.Focus(target);
                });
        }

        private List<FrameworkElement> BuildOrderedEntryControls()
        {
            var list = new List<FrameworkElement>
            {
                txtNotes,
                txtAllocation,
                selCategory,
                txtUnits,
                selRelatedAccount,
                selAsset,
                selProject,
                selPerson
            };

            for (var i = 0; i < list.Count; i++)
            {
                var index = i;
                var ctrl = list[i];
                ctrl.MouseEnter -= OnEntryControlMouseEnter;
                ctrl.MouseEnter += OnEntryControlMouseEnter;
                ctrl.Tag = index;
            }

            if (TransactionDateLabel != null)
            {
                TransactionDateLabel.MouseEnter -= OnDateLabelMouseEnter;
                TransactionDateLabel.MouseEnter += OnDateLabelMouseEnter;
            }

            return list;
        }

        private void OnDateLabelMouseEnter(object sender, MouseEventArgs e)
        {
            _orderedEntryControls ??= BuildOrderedEntryControls();
            var dateIndex = _orderedEntryControls.IndexOf(dateTransaction);
            if (dateIndex >= 0)
            {
                ActivateEntryAtIndex(dateIndex, focusControl: false);
            }
        }

        private void OnEntryControlMouseEnter(object sender, MouseEventArgs e)
        {
            if (_orderedEntryControls == null || sender is not FrameworkElement fe || fe.Tag is not int index)
                return;

            ActivateEntryAtIndex(index, focusControl: false);
        }

        private void ActivateEntryAtIndex(int targetIndex, bool focusControl)
        {
            if (_orderedEntryControls == null || targetIndex < 0 || targetIndex >= _orderedEntryControls.Count)
                return;

            if (_activeEntryIndex >= 0 && _activeEntryIndex < _orderedEntryControls.Count && _activeEntryIndex != targetIndex)
            {
                SetEntrySelected(_orderedEntryControls[_activeEntryIndex], false);
            }

            _activeEntryIndex = targetIndex;
            SetEntrySelected(_orderedEntryControls[targetIndex], true);

            if (focusControl)
            {
                _ = FocusEntryControl(_orderedEntryControls[targetIndex]);
            }
            else if (IsKeyboardFocusWithin)
            {
                // Clear stale keyboard focus outline (e.g. on EditButton) when selecting via mouse hover
                var fallbackTarget = (IInputElement?)scrollViewer ?? this;
                var scope = FocusManager.GetFocusScope(fallbackTarget as DependencyObject);
                if (scope != null)
                    FocusManager.SetFocusedElement(scope, fallbackTarget);
                Keyboard.Focus(fallbackTarget);
            }
        }
        private static bool CanDataGridHandleArrow(DataGrid grid, Key key)
        {
            if (!grid.IsKeyboardFocusWithin)
                return false;

            var count = grid.Items.Count;
            if (count == 0)
                return false;

            var idx = grid.SelectedIndex;
            if (key == Key.Up)
                return idx > 0;

            if (key == Key.Down)
                return idx < count - 1;

            return true;
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down)
            {
                var sourceGrid = FindVisualAncestor<DataGrid>(e.OriginalSource as DependencyObject)
                                 ?? FindVisualAncestor<DataGrid>(Keyboard.FocusedElement as DependencyObject);
                if (sourceGrid != null && CanDataGridHandleArrow(sourceGrid, e.Key))
                {
                    base.OnPreviewKeyDown(e);
                    return;
                }

                if (dateTransaction.IsDropDownOpen)
                {
                    base.OnPreviewKeyDown(e);
                    return;
                }

                var kbFocused = Keyboard.FocusedElement as DependencyObject;
                var focusedDo = kbFocused ?? e.OriginalSource as DependencyObject;
                if (focusedDo != null && IsAnyComboBoxDropDownOpen(focusedDo))
                {
                    base.OnPreviewKeyDown(e);
                    return;
                }

                _orderedEntryControls ??= BuildOrderedEntryControls();
                var step = e.Key == Key.Down ? 1 : -1;

                var currentIndex = (_activeEntryIndex >= 0 && _activeEntryIndex < _orderedEntryControls.Count)
                    ? _activeEntryIndex
                    : FindContainingEntryIndex(kbFocused);

                int targetIndex;
                if (sourceGrid != null && !CanDataGridHandleArrow(sourceGrid, e.Key))
                {
                    // Exiting DataGrid at top or bottom edge back into the entry list
                    targetIndex = e.Key == Key.Up
                        ? _orderedEntryControls.Count - 1
                        : 0;
                }
                else if (currentIndex == -1)
                {
                    // Only default to top/bottom when no item is focused or previously active
                    targetIndex = e.Key == Key.Down ? 0 : _orderedEntryControls.Count - 1;
                }
                else
                {
                    targetIndex = currentIndex + step;
                    if (targetIndex < 0 || targetIndex >= _orderedEntryControls.Count)
                    {
                        base.OnPreviewKeyDown(e);
                        return;
                    }
                }

                if (DataContext is ManageClassificationViewModel vm &&
                    currentIndex >= 0 &&
                    currentIndex < _orderedEntryControls.Count)
                {
                    var orderedContexts = _orderedEntryControls
                        .Select(ctrl => ctrl.DataContext)
                        .Where(dc => dc != null)
                        .ToList();

                    var currentContext = _orderedEntryControls[currentIndex].DataContext;
                    if (currentContext != null && orderedContexts.Count == _orderedEntryControls.Count)
                    {
                        vm.SelectAdjacentItem(orderedContexts, currentContext, step);
                    }
                }

                ActivateEntryAtIndex(targetIndex, focusControl: true);
                e.Handled = true;
                return;
            }

            base.OnPreviewKeyDown(e);
        }
        private int FindContainingEntryIndex(DependencyObject? current)
        {
            if (current == null || _orderedEntryControls == null)
                return -1;

            while (current != null)
            {
                for (var i = 0; i < _orderedEntryControls.Count; i++)
                {
                    if (current == _orderedEntryControls[i])
                        return i;
                }
                current = VisualTreeHelper.GetParent(current);
            }

            return -1;
        }

        private static bool FocusEntryControl(FrameworkElement entryControl)
        {
            if (!entryControl.IsVisible || !entryControl.IsEnabled)
                return false;

            entryControl.BringIntoView();

            UIElement? target;
            if (entryControl is DatePicker dp)
            {
                dp.ApplyTemplate();
                dp.UpdateLayout();
                target = dp.Template.FindName("PART_TextBox", dp) as UIElement
                         ?? FindFocusableInput(dp);
            }
            else
            {
                target = FindFocusableInput(entryControl);
            }

            // Display-mode TextEntryControl has no active TextBox yet; selection state is already applied
            if (target == null || !target.IsEnabled || target.Visibility != Visibility.Visible)
                return true;

            if (!target.Focusable)
                target.Focusable = true;

            var scope = FocusManager.GetFocusScope(target);
            if (scope != null)
                FocusManager.SetFocusedElement(scope, target);

            Keyboard.Focus(target);
            _ = target.Focus();

            if (target is TextBoxBase tb)
                tb.SelectAll();

            if (!target.IsKeyboardFocused)
            {
                _ = target.Dispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.Input,
                    () =>
                    {
                        var retryScope = FocusManager.GetFocusScope(target);
                        if (retryScope != null)
                            FocusManager.SetFocusedElement(retryScope, target);

                        Keyboard.Focus(target);
                        _ = target.Focus();

                        if (target is TextBoxBase retryTb)
                            retryTb.SelectAll();
                    });
            }

            return true;
        }

        private static T? FindVisualAncestor<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match)
                    return match;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        private static UIElement? FindFocusableInput(DependencyObject parent)
        {
            var count = VisualTreeHelper.GetChildrenCount(parent);
            for (var i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);

                var inner = FindFocusableInput(child);
                if (inner != null)
                    return inner;

                if (child is UIElement ui &&
                    ui.Focusable &&
                    ui.IsEnabled &&
                    ui.Visibility == Visibility.Visible &&
                    (ui is TextBoxBase || ui is ComboBox || ui is ButtonBase || ui is Selector))
                {
                    return ui;
                }
            }

            if (parent is UIElement self &&
                self.Focusable &&
                self.IsEnabled &&
                self.Visibility == Visibility.Visible)
            {
                return self;
            }

            return null;
        }

        private void SetEntrySelected(FrameworkElement entry, bool isSelected)
        {
            if (entry == null)
            {
                Debug.WriteLine("[NavSelect] entry is null");
                return;
            }

            if (entry == dateTransaction || entry == TransactionDateLabel)
            {
                if (DataContext is ManageClassificationViewModel vm)
                {
                    vm.IsDateSelected = isSelected;
                    Debug.WriteLine($"[NavSelect] {entry.Name} -> IsDateSelected = {vm.IsDateSelected}");
                    //Debug.WriteLine($"[NavSelect] SameAsPopupVM={ReferenceEquals(DataContext, ViewModelApplication.CurrentPopupViewModel)}, Hash={DataContext?.GetHashCode()}");
                }
                else
                {
                    Debug.WriteLine($"[NavSelect] {entry.Name} -> DataContext is {DataContext?.GetType().Name ?? "null"}");
                }
                return;
            }

            var dc = entry.DataContext;
            if (dc == null)
            {
                Debug.WriteLine($"[NavSelect] {entry.Name} ({entry.GetType().Name}) -> DataContext is NULL");
                return;
            }

            if (dc is ISelectable selectable)
            {
                selectable.IsSelected = isSelected;
                Debug.WriteLine($"[NavSelect] {entry.Name} ({dc.GetType().Name}) -> ISelectable.IsSelected = {selectable.IsSelected}");
                return;
            }

            var prop = dc.GetType().GetProperty(
                nameof(ISelectable.IsSelected),
                BindingFlags.Instance | BindingFlags.Public);

            if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool))
            {
                prop.SetValue(dc, isSelected);
                var readBack = prop.GetValue(dc);
                Debug.WriteLine($"[NavSelect] {entry.Name} ({dc.GetType().Name}).IsSelected -> set {isSelected}, readBack = {readBack}");
                return;
            }

            Debug.WriteLine($"[NavSelect] {entry.Name} -> {dc.GetType().Name} has NO writable bool 'IsSelected' property");
        }
        private void WireDateHoverEvents()
        {
            Debug.WriteLine($"[WireDateHoverEvents] dateTransaction={dateTransaction != null}, DateRowBorder={DateRowBorder != null}");

            if (dateTransaction != null)
            {
                dateTransaction.MouseEnter -= OnDateControlMouseEnter;
                dateTransaction.MouseEnter += OnDateControlMouseEnter;
                dateTransaction.PreviewMouseMove -= OnDateControlMouseEnter;
                dateTransaction.PreviewMouseMove += OnDateControlMouseEnter;
            }

            if (DateRowBorder != null)
            {
                DateRowBorder.Background ??= Brushes.Transparent;
                DateRowBorder.MouseEnter -= OnDateControlMouseEnter;
                DateRowBorder.MouseEnter += OnDateControlMouseEnter;
            }
        }

        private void OnDateControlMouseEnter(object sender, MouseEventArgs e)
        {
            Debug.WriteLine($"[OnDateControlMouseEnter] sender={(sender as FrameworkElement)?.Name}, originalSource={(e.OriginalSource as FrameworkElement)?.Name ?? e.OriginalSource?.GetType().Name}");

            _orderedEntryControls ??= BuildOrderedEntryControls();
            var dateIndex = _orderedEntryControls.IndexOf(dateTransaction);
            if (dateIndex >= 0)
            {
                ActivateEntryAtIndex(dateIndex, focusControl: false);
            }
        }
        private static bool IsDescendantOf<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T)
                    return true;
                current = VisualTreeHelper.GetParent(current);
            }
            return false;
        }

        private static bool IsAnyComboBoxDropDownOpen(DependencyObject? start)
        {
            while (start != null)
            {
                if (start is ComboBox cb && cb.IsDropDownOpen)
                    return true;
                start = VisualTreeHelper.GetParent(start);
            }
            return false;
        }

        private void TextEntryControl_Loaded(object sender, RoutedEventArgs e)
        {
        }

        private void ScrollViewer_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Check if user pressed Ctrl + Enter (Return)
            if ((e.Key == Key.Return || e.Key == Key.Enter) &&
                (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (DataContext is ManageClassificationViewModel vm && vm.FocusAddClassificationCommand != null)
                {
                    if (vm.FocusAddClassificationCommand.CanExecute(null))
                    {
                        vm.FocusAddClassificationCommand.Execute(null);
                    }
                }

                // CRITICAL: Mark the event as fully handled so it stops bubbling
                // and doesn't trigger parent window shortcuts or default commands (like closing)
                e.Handled = true;
            }
        }

        private void TreeView_KeyBoard(object sender, KeyEventArgs e)
        {
        }

        private void DataGridRow_KeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.IsKeyDown(Key.F2) && ((DocDataViewModel)Transaction.CurrentItem).Model.DocURL != "\\somepath\\filename.jpg")
            {
                ((ManageClassificationViewModel)DataContext).OpenDocument((DocDataViewModel)Transaction.CurrentItem);
                e.Handled = true;
            }
            else if (Keyboard.IsKeyDown(Key.Insert))
            {
                // link a new document if the placeholder is still not used, otherwise, create a new placeholder and fill
                ((ManageClassificationViewModel)DataContext).BrowseImage();
                e.Handled = true;
            }
            else if (Keyboard.IsKeyDown(Key.Delete))
            {
                // link a new document if the placeholder is still not used, otherwise, create a new placeholder and fill
                ((ManageClassificationViewModel)DataContext).RemoveDocument((DocDataViewModel)Transaction.CurrentItem);
                e.Handled = true;
            }
        }

        private void DataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // if no document has been linked to the dummy placeholder yet, add a document into the placeholder...
            if (((DocDataViewModel)Transaction.CurrentItem).Model.DocURL != "\\somepath\\filename.jpg")
                ((ManageClassificationViewModel)DataContext).OpenDocument((DocDataViewModel)Transaction.CurrentItem);
            else
                ((ManageClassificationViewModel)DataContext).BrowseImage();

            e.Handled = true;
        }

        private void DataGridRow_MouseRightClick(object sender, MouseButtonEventArgs e)
        {
            // Find the cell or row clicked
            var dep = (DependencyObject)e.OriginalSource;
            while ((dep != null) && !(dep is DataGridCell) && !(dep is DataGridColumnHeadersPresenter))
            {
                dep = VisualTreeHelper.GetParent(dep);
            }

            if (dep is DataGridCell cell && !cell.IsEditing && !cell.IsReadOnly)
            {
                if (!cell.IsFocused)
                {
                    cell.Focus();
                }

                var dataGrid = FindVisualParent<DataGrid>(cell);
                // Begin editing on the single right click
                dataGrid?.BeginEdit(e);
            }
        }

        private void TextBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                textBox.Focus();
                textBox.SelectAll();
            }
        }

        // Helper method to traverse the visual tree
        private static T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            var parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null) return null;
            if (parentObject is T parent) return parent;
            return FindVisualParent<T>(parentObject);
        }

        private void NavigateOn()
        { }
        // TO DO: add spinners to commit buttons
    }
}