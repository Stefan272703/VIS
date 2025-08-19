using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.UI;

namespace VIS.DuctExporter
{
    /// <summary>
    /// Логика взаимодействия для MainView_DuctParameterExporter_.xaml
    /// </summary>
    public partial class MainView_DuctParameterExporter_ : Window
    {
        public MainView_DuctParameterExporter_()
        {
            InitializeComponent();
        }

        private void Button_Cancel(object sender, RoutedEventArgs e)
        {
            IsCancelled = true;
            TaskDialog.Show("Отмена", "Дейсвтие отменено пользователем");
            Close();

        }

        private void Button_Check_Correct(object sender, RoutedEventArgs e)
        {
            IsClicked_Correct = true;
            string str = text_format.Text;
            if (Regex.IsMatch(str, @"^[0-9\s;]+$"))
            {
                buttonOK.IsEnabled = true;
                string[] parts = str.Replace(" ", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

                //List<int> numbers = new List<int>();
                foreach (var part in parts)
                {
                    //numbers.Add(int.Parse(part));
                    numbers_.Add(int.Parse(part));
                    //MessageBox.Show($"{part}");
                }

                MessageBox.Show("Значения введены корректно", "Формат", MessageBoxButton.OK, MessageBoxImage.None);
            }
            else
            {
                MessageBox.Show("Не соответсвует формату", "Формат", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            buttonOK.IsEnabled = false;
        }

        private void Button_OK(object sender, RoutedEventArgs e)
        {
            IsOk = true;
            Close();
        }

        public string text_format_ = "";

        public List<int> numbers_ = new List<int>();
        public bool IsClicked_Correct { get; private set; } = false;
        public bool IsCancelled { get; private set; } = false;

        public bool IsOk { get; private set; } = false;
        public string Text_format { get; private set; } = "";

    }
}
