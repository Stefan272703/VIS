using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;

using System.Runtime.CompilerServices;

using System.Windows;

using Autodesk.Revit.DB;


namespace VIS.NewPlugin
{
    /// <summary>
    /// Логика взаимодействия для View_Classifiers.xaml
    /// </summary>
    public partial class View_Classifiers : Window
    {

        //private HashSet<string> _classifiers;
        private Dictionary<ElementId, HashSet<(string, string)>> Categories_codes; // получаем Категории и коды по классификатору

        static public HashSet<string> Codes = new HashSet<string>(); // сохранение выбранных кодов 
        private Document _document;
        static public bool IsOK = false;


        public View_Classifiers(Dictionary<ElementId,HashSet<(string,string)>> _info , Document _doc)
        {
            _document = _doc;
            Categories_codes = _info;
            InitializeComponent();
            //_classifiers = classifiers;
        }

        private void Button_Back(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Button_OK(object sender, RoutedEventArgs e)
        {
            Codes = GetSelectedCodes();
            IsOK = true;
            // Закрываем текущее окно
            this.Close();

            // Закрываем родительское окно (View_Categories), если оно есть
            if (this.Owner is View_Categories categoriesWindow)
            {
                categoriesWindow.Close();

                // Закрываем главное окно (MainView_specs), если оно есть
                if (categoriesWindow.Owner is MainView_Specs mainWindow_specs)
                {
                    mainWindow_specs.Close();

                    // Закрываем главное окно (MainView), если оно есть
                    if (mainWindow_specs.Owner is MainView mainWindow)
                    {
                        mainWindow.Close();
                    }
                }
                // Закрываем главное окно (MainView), если оно есть
            }
        }

        private void TreeView_classifiers_Initialized(object sender, EventArgs e)
        {
            TreeView_classifiers.Items.Clear(); // очищаем заранее дерево перед внесением новых данных

            var groupItem = new CheckBoxItem
            {
                Header = "Коды по классификатору",
                IsChecked = true,
            };
            //string output = "";
            HashSet<string> headers_collected = new HashSet<string>();
            foreach (var categoryId in Categories_codes)
            {
                foreach (var code in categoryId.Value) 
                {
                    //output = string.Format("{0}{1}", code.Item1.PadRight(30));

                    //if (code.Item1 == string.Empty) continue;
                    if(headers_collected.Contains(code.Item1)) continue;
                    var check_item = new CheckBoxItem
                    {
                        Header = code.Item1,
                        Description = "    " + code.Item2.PadLeft(30),
                        IsChecked = true,
                    };
                    headers_collected.Add(code.Item1);
                    groupItem.Children.Add(check_item);
                }
            }

            TreeView_classifiers.Items.Add(groupItem);

        }

        public HashSet<string> GetSelectedCodes()
        {
            var selected_codes = new HashSet<string>();

            foreach (CheckBoxItem rootItem in TreeView_classifiers.Items)
            {
                CollectSelectedCodes(rootItem, selected_codes);
            }

            return selected_codes;
        }

        private void CollectSelectedCodes(CheckBoxItem item, HashSet<string> selected_codes)
        {
            if (item.IsChecked == true /*&& item.Header != null*/)
            {
                selected_codes.Add(item.Header); // Добавляем к категории коды по классификатору
            }

            foreach (var child in item.Children)
            {

                CollectSelectedCodes(child, selected_codes);
            }
        }
        private class CheckBoxItem : INotifyPropertyChanged
        {
            private bool? _isChecked = false;
            private string _header;
            private string _description;
            private CheckBoxItem _parent;

            public string Header
            {
                get => _header;
                set { _header = value; OnPropertyChanged(); }
            }

            public string Description
            {
                get => _description;
                set { _description = value; OnPropertyChanged(); }
            }

            public bool? IsChecked
            {
                get => _isChecked;
                set { SetIsChecked(value, true, true); }
            }



            //public ElementId ElementId { get; set; }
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
    }

}
