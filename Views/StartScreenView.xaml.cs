using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Globalization;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class StartScreenView : UserControl
    {
        public StartScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            UpdateFormatSelection(viewModel.SelectedFormat);
        }

        private void FormatOption_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (DataContext is PhotoBoothViewModel vm && sender is FrameworkElement element && element.Tag is string format)
            {
                vm.SelectedFormat = format;
                UpdateFormatSelection(format);
            }
        }

        private void UpdateFormatSelection(string format)
        {
            if (format == "2x6")
            {
                Option2x6.BorderThickness = new System.Windows.Thickness(4);
                Option4x6.BorderThickness = new System.Windows.Thickness(2);
            }
            else
            {
                Option4x6.BorderThickness = new System.Windows.Thickness(4);
                Option2x6.BorderThickness = new System.Windows.Thickness(2);
            }
        }
    }

    public class FormatMatchConverter : IMultiValueConverter
    {
        public object Convert(object[] values, System.Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 2)
                return false;

            var optionTag = values[0]?.ToString();
            var selected = values[1]?.ToString();
            return string.Equals(optionTag, selected, System.StringComparison.OrdinalIgnoreCase);
        }

        public object[] ConvertBack(object value, System.Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new System.NotImplementedException();
        }
    }
}

