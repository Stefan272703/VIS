using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace VIS.NewPlugin
{
    /// <summary>
    /// Логика взаимодействия для MainView.xaml
    /// </summary>
    public partial class MainView : Window
    {
        private Document _document;
        public HashSet<ElementId> views = new HashSet<ElementId>();

        public MainView(Document doc)
        {
            _document = doc;
            InitializeComponent();
        }

        public bool isCanceled = false;
        //public bool isDisabled = false;
        //static public MainView mainview;

        private class CheckBoxItem : INotifyPropertyChanged
        {
            private bool? _isChecked = false;
            private string _header;
            private CheckBoxItem _parent;

            public string Header
            {
                get => _header;
                set { _header = value; OnPropertyChanged(); }
            }

            public bool? IsChecked
            {
                get => _isChecked;
                set { SetIsChecked(value, true, true); }
            }

            public ElementId ElementId { get; set; }
            public ObservableCollection<CheckBoxItem> Children { get; } = new ObservableCollection<CheckBoxItem>();

            public event PropertyChangedEventHandler PropertyChanged;

            public CheckBoxItem(CheckBoxItem parent = null)
            {
                _parent = parent;
            }

            public event Action CheckStateChanged;

            private void SetIsChecked(bool? value, bool updateChildren, bool updateParent)
            {
                if (_isChecked == value) return;

                _isChecked = value;
                OnPropertyChanged(nameof(IsChecked));

                if (updateChildren && _isChecked.HasValue)
                {
                    foreach (var child in Children)
                    {
                        child.SetIsChecked(_isChecked, true, false);
                    }
                }

                if (updateParent && _parent != null)
                {
                    _parent.VerifyCheckState();
                }

                CheckStateChanged?.Invoke(); // Добавляем вызов события
            }

            private void VerifyCheckState()
            {
                bool? state = null;
                for (int i = 0; i < Children.Count; ++i)
                {
                    bool? current = Children[i].IsChecked;
                    if (i == 0)
                    {
                        state = current;
                    }
                    else if (state != current)
                    {
                        state = null;
                        break;
                    }
                }
                SetIsChecked(state, false, true);
            }

            protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        public List<ElementId> GetSelectedSheets()
        {
            var selectedIds = new List<ElementId>();

            foreach (CheckBoxItem rootItem in TreeView_sheets.Items)
            {
                CollectSelectedSheets(rootItem, selectedIds);
            }

            return selectedIds;
        }

        private void CollectSelectedSheets(CheckBoxItem item, List<ElementId> selectedIds)
        {
            if (item.IsChecked == true && item.ElementId != null)
            {
                selectedIds.Add(item.ElementId);
            }

            foreach (var child in item.Children)
            {
                CollectSelectedSheets(child, selectedIds);
            }
        }
        private void TreeView_sheets_Initialized(object sender, EventArgs e)
        {
            var group_sheets = GroupSheets.GetGroup_Sheets();
            TreeView_sheets.Items.Clear();

            foreach (var group in group_sheets)
            {
                //bool flag = false;
                ////проверка (выводим только группы листов с графической частью - видами)
                //foreach (var sheet in group.Value)
                //{
                //    if((_document.GetElement(sheet.Item2) as ViewSheet).GetAllPlacedViews().Count() != 0 )
                //    {
                //        var collection = (_document.GetElement(sheet.Item2) as ViewSheet).GetAllPlacedViews().ToHashSet();
                //        int count = 0;
                //        foreach (var colId in collection) // смотрим, есть ли виды на листе
                //        {
                //            if((_document.GetElement(colId) as View).Title.Contains("Легенда:")) // не учитываем легенды
                //            {
                //                continue;
                //            }
                //            else // иначе, если это вид без легенды
                //            {
                //                count++;
                //            }
                //        }


                //        if(count != 0) // если есть виды
                //        {
                //            flag = true;
                //        }

                //        }
                //    }

                //if (flag == true)
                //{
                    var groupItem = new CheckBoxItem
                    {

                        Header = group.Key,
                        IsChecked = true
                    };


                    foreach (var sheet in group.Value)
                    {
                        var sheetItem = new CheckBoxItem(groupItem)
                        {
                            Header = sheet.Item1 + "  ",
                            IsChecked = true,
                            ElementId = sheet.Item2
                        };
                        groupItem.Children.Add(sheetItem);
                    }

                    TreeView_sheets.Items.Add(groupItem);
                //}
            }
        }

        private void Button_Categories(object sender, RoutedEventArgs e)
        {
            //GetViewsFromSheets();

            MainView_Specs mainview_specs = new MainView_Specs(_document, GetSelectedSheets());
            mainview_specs.Owner = this; // Устанавливаем владельца (Owner) для второго окна
            this.IsEnabled = false; // Делаем первое окно неактивным(необязательно, так как Owner автоматически управляет этим)
            mainview_specs.Closed += (s, args) => this.IsEnabled = true; // Подписываемся на событие закрытия второго окна, чтобы снова активировать первое
            mainview_specs.ShowDialog();

            //View_Categories view_Categories = new View_Categories(GetSelectedSheets(), _document); // передаем в окно с категориями список выбранных листов
            //view_Categories.Owner = this; // Устанавливаем владельца (Owner) для второго окна
            //this.IsEnabled = false; // Делаем первое окно неактивным(необязательно, так как Owner автоматически управляет этим)
            //view_Categories.Closed += (s, args) => this.IsEnabled = true; // Подписываемся на событие закрытия второго окна, чтобы снова активировать первое
            //view_Categories.ShowDialog();
            
        }

        private void Button_Cancel(object sender, RoutedEventArgs e)
        {

            isCanceled = true;
            Close();
        }
    }
}
