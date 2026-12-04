using CsvHelper;
using Fasetto.Word.Core;
using System;
using System.Collections.ObjectModel;
using System.Data;
using System.Dynamic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static Fasetto.Word.DI;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;

namespace Fasetto.Word
{
    /// <summary>
    /// Interaction logic for HierarchyManagementControl.xaml
    /// </summary>
    public partial class TransactionDetailControl : UserControl
    {

        #region Public Properties

        //public string ControlTitle { get; set; } = "Title of Control";

        #endregion//Public Properties

        #region Public Commands
        /// <summary>
        /// The command to close the settings menu
        /// </summary>
        //public ICommand CloseCommand { get; set; }
        #endregion//Public Commands


        public bool TransactionBuildIsRunning { get; set; }
        //private BulkReconDataModel mBulkReconItem;
        //private BulkReconListDataModel mBulkRecon = new BulkReconListDataModel();
        //public BulkReconResultListApiModel mBulkReconApi = new BulkReconResultListApiModel();
        public TransactionDetailTreeViewModel mTransactionDetailTreeView;
        //public BulkReconListDataModel mBRDML;
        private string mTableName;


        private readonly HierarchyTreeViewModel mHierarchyTree;
        private string mSourceCategory;
        private string mSourceCategoryName;
        private string mDestinationCategoryID, mDestinationID, mSourceID, mParentID;
        private string mDestinationCategoryName;
        private bool mIsSourceObtained = false, mIsEqual = false;
        private Point mLastMouseDown;
        private TreeViewItem mTargetT, mSource;
        private HierarchyViewModel mDraggedItemTest, mDraggedItem, mTarget;
        //private readonly object mFamilyTree;
        private readonly HierarchyViewModel mTargetTest;
        public string DisplayTitle { get; set; }
     

        //[Obsolete]
        //public HierarchyManagementControl(HierarchyManagementTreeDataModel hierarchyManagementTreeDataModel)
        public TransactionDetailControl()
        {

            //if (ViewModelApplication.CurrentPopupViewModel != null && ViewModelApplication.CurrentPopupViewModel.GetType().Name == "TransactionDetailTreeViewModel")
            // DataContext = (TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel; 
            //else
            //    DataContext   = (TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel;
            DataContext = ViewModelApplication.CurrentPopupViewModel as TransactionDetailTreeViewModel;
            //mTransactionDetailTreeView = new TransactionDetailTreeViewModel("5249FFEB-6907-46AA-9204-D4527E11F9CE", mReturnTransactionDetail.TimeStart, mReturnTransactionDetail.TimeEnd);

            //ViewModelApplication.CurrentPopupViewModel = new TransactionDetailTreeViewModel();

            InitializeComponent();
            Loaded += (_, _) => ScheduleRestoreSelectedRow();
            IsVisibleChanged += OnTransactionDetailControlIsVisibleChanged;
        }

        private void OnTransactionDetailControlIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is true)
            {
                ScheduleRestoreSelectedRow();
            }
        }

        private void ScheduleRestoreSelectedRow()
        {
            if (!IsVisible)
                return;

            Dispatcher.BeginInvoke(
                new Action(RestoreSelectedRow),
                DispatcherPriority.Loaded);
        }

        private void RestoreSelectedRow()
        {
            if (ViewModelApplication.CurrentPopupViewModel is not TransactionDetailTreeViewModel detailVm)
                return;

            if (!ReferenceEquals(DataContext, detailVm))
                DataContext = detailVm;

            var target = detailVm.MSelected;
            if (target == null || detailVm.TransactionDetail == null)
                return;

            var match = detailVm.TransactionDetail
                .FirstOrDefault(x => x.KCategoryID != null && x.KFinActualID.Equals(target.KFinActualID));

            if (match != null)
            {
                detailVm.MSelected = match;
                TransactionDetail.SelectedItem = match;

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    TransactionDetail.UpdateLayout();
                    TransactionDetail.ScrollIntoView(match);

                    if (TransactionDetail.Columns.Count > 0)
                    {
                        TransactionDetail.ScrollIntoView(match, TransactionDetail.Columns[0]);
                    }
                }), DispatcherPriority.ContextIdle);
            }
        }

        private void DataGridRow_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var row = sender as DataGridRow;
            var TransactionDetailRec = row.DataContext as TransactionDetailViewModel;
                NavigateOn();

            //MessageBox.Show($"The timeslot selected is {TransactionDetailRec.TimeStart}") ;
        }
        /// <summary>
        /// pressing 'Enter' on row of DataGrid object will 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DataGridRow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                NavigateOn();

                ////var Trans = ((TransactionTreeViewModel)PriorPopup).Trans_action;

            }
            else
            if (e.Key == Key.Insert)
            {
               AddCredit();

                ////var Trans = ((TransactionTreeViewModel)PriorPopup).Trans_action;

            }
            else
            if (Keyboard.IsKeyDown(Key.F2))
            {
                Generate();
            }

        }
        private void BulkRecon_OnSelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
        {
            //var row = sender as DataGridRow;
            //var bulkReconRec = row.DataContext as BulkReconViewModel;
            //MessageBox.Show($"The timeslot selected is {bulkReconRec.TimeSlotStart}");
        }
        /// <summary>
        /// When right button is clicked calculate aggregate variance for all meters served by bulk meter
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void DataGridRow_MouseRightClick(object sender, MouseButtonEventArgs e)
        {
         //   var tempBR = new ObservableCollection<TransactionDetailViewModel>();
         //   foreach (var tBR in TransactionDetail.ItemsSource)
         //       tempBR.Add((TransactionDetailViewModel)tBR);
         //   var mmBulk = ((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mBulkMeter; //5249ffeb-6907-46aa-9204-d4527e11f9ce
         //   var prematch = tempBR.Where(x => x.BulkMeter == ((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mBulkMeter).ToList();
         //   var mBulkReading = tempBR.Where(x => x.BulkMeter == ((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mBulkMeter).ToList().FirstOrDefault().Volume;
         //   var matches = tempBR.Where(x => x.BulkMeter != ((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mBulkMeter).ToList();
         //   decimal mConsumerReading = 0;
         //   foreach (var category in matches)
         //       mConsumerReading +=category.Volume;
         //   var timeDiff = (((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mTimeEnd - ((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mTimeStart);
         //   var mHrs = (decimal)timeDiff.TotalHours;
         //   if (timeDiff.TotalHours > 24)

         //   { mHrs = (((decimal)(((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mTODEnd - ((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).mTODStart)) +1) / 24 * mHrs;
            
         //   };

         //var mDifference = mBulkReading - mConsumerReading;
         //   var mDiscrepancyRate = Math.Round((mDifference / mHrs),2);
         //   MessageBox.Show($"Volume through bulk: {mBulkReading} \n Aggregate consumer volume:  {mConsumerReading}\n Volume difference:  {mDifference}\n Hours of Consumption: {Math.Round(mHrs,2)} \n Mismatch Rate per Hour: {mDiscrepancyRate}");
        }
        private void TreeView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            //var tst = e.OriginalSource;
            //if (e.ChangedButton == MouseButton.Left)

            //{
            //    if (((TreeViewItem)sender).IsSelected)
            //    {
            //        if (!((TreeViewItem)sender).IsExpanded)
            //        {
            //            ((TreeViewItem)sender).IsExpanded = true;
            //            e.Handled = true;
            //        }
            //        else 
            //        { 
            //        
            //        EditHierarchyElement();
            //        
            //    }
            //}

            //    mDraggedItem = null;
            //mSource =(TreeViewItem)sender;
            if (e.ChangedButton == MouseButton.Left)
            {
                
                if (((TreeViewItem)sender).IsSelected  && (((TreeViewItem)sender).IsExpanded ||(((HierarchyViewModel)((TreeViewItem)sender).DataContext).Children.Count() == 0)))
                {

                    //e.Handled = true;
                    //EditHierarchyElement();
                }
                //
            }

            //mDraggedItem = (HierarchyViewModel)tvParameters.SelectedItem;
            //mSourceCategoryName = mDraggedItem.ShortName;

            //e.Handled = true; This cannot be set if the correct object is to be retrieved
        }





        /// <summary>
        /// when called, this method will determine whether more detail is available for further selection and will either
        /// pass control to the Manage Classification window directly or first display transaction detail allocations made
        /// 
        /// </summary>

        private void NavigateOn()
        {

            ViewModelApplication.PopupVisible = false;
            var MSelected = (TransactionViewModel)TransactionDetail.SelectedItem;
            var RawTable = TransactionDetail.Items.SourceCollection;
            //var tmp = ViewModelApplication.CurrentPopupViewModel;
            
            var tempTDList = new ObservableCollection<TransactionViewModel>();
            foreach (var tBR in RawTable)
                tempTDList.Add((TransactionViewModel)tBR);

            //ViewModelApplication.CurrentPopupContent = PopupContent.AddElement;

            ViewModelApplication.CurrentPopupViewModel = new ManageClassificationViewModel(tempTDList, MSelected);
            
            //ViewModelApplication.CurrentPopupContent = PopupContent.Classify;
            ViewModelApplication.CurrentPageViewModel = ViewModelApplication.CurrentPageViewModel;
            ViewModelApplication.CurrentPopupContent = PopupContent.Classify;
            //((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).ControlTitle = "Bulk Meter Recon Detail: " + ShortName;
            //var mCurrentPopupViewModel = ViewModelApplication.CurrentPopupViewModel;
            ////New popup is only activated if name differs from current popup (irrespective of view model content)
            //ViewModelApplication.CurrentPopupContent = PopupContent.AddElement;
            //ViewModelApplication.CurrentPopupViewModel =  mCurrentPopupViewModel;
            //ViewModelApplication.CurrentPopupContent = PopupContent.TransactionDetail;
            ViewModelApplication.PopupVisible = true;

        }

        private void AddCredit()
        {

            ViewModelApplication.PopupVisible = false;
            var MSelected = (TransactionViewModel)TransactionDetail.SelectedItem;
            var RawTable = TransactionDetail.Items.SourceCollection;

            var tempTDList = new ObservableCollection<TransactionViewModel>();
            foreach (var tBR in RawTable)
                tempTDList.Add((TransactionViewModel)tBR);

            //ViewModelApplication.CurrentPopupContent = PopupContent.AddElement;

            ViewModelApplication.CurrentPopupViewModel = new ManageClassificationViewModel(tempTDList, MSelected);

            //ViewModelApplication.CurrentPopupContent = PopupContent.Classify;
            ViewModelApplication.CurrentPageViewModel = ViewModelApplication.CurrentPageViewModel;
            ViewModelApplication.CurrentPopupContent = PopupContent.Classify;
            //((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).ControlTitle = "Bulk Meter Recon Detail: " + ShortName;
            //var mCurrentPopupViewModel = ViewModelApplication.CurrentPopupViewModel;
            ////New popup is only activated if name differs from current popup (irrespective of view model content)
            //ViewModelApplication.CurrentPopupContent = PopupContent.AddElement;
            //ViewModelApplication.CurrentPopupViewModel =  mCurrentPopupViewModel;
            //ViewModelApplication.CurrentPopupContent = PopupContent.TransactionDetail;
            ViewModelApplication.PopupVisible = true;

        }



        private void Generate()
        {

            var fileName = @"C:\Temp\Transaction Records "
            //+
            //    ((SWBillingPageViewModel)ViewModelApplication.CurrentPageViewModel).SelectedBillingPeriod.TimeStart.ToString("d_MM_yyyy")
            //+ " TO " + ((SWBillingPageViewModel)ViewModelApplication.CurrentPageViewModel).SelectedBillingPeriod.TimeEnd.ToString("d_MM_yyyy")
            + ".csv";
            try
            {
                using (var writer = new StreamWriter(fileName))
                {
                    using (var csvOut = new CsvWriter(writer, CultureInfo.InvariantCulture))
                    {
                        csvOut.WriteRecords(((TransactionDetailTreeViewModel)ViewModelApplication.CurrentPopupViewModel).TransactionDetail);
                    }
                }
            }
            catch (Exception exp)
            {
                Console.Write(exp.Message);
            }
        }


















    }
}
