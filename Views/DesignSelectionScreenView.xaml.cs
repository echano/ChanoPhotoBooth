using System.Windows;
using System.Windows.Controls;
using ChanoPhotoBooth.Models;
using ChanoPhotoBooth.ViewModels;

namespace ChanoPhotoBooth.Views
{
    public partial class DesignSelectionScreenView : UserControl
    {
        private readonly PhotoBoothViewModel _viewModel;

        public DesignSelectionScreenView(PhotoBoothViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            
            // Set initial radio button state
            if (_viewModel.SelectedFormat == "4x6")
                Format4x6.IsChecked = true;
            else
                Format2x6.IsChecked = true;
        }

        private void Format_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.RadioButton radioButton && radioButton.IsChecked == true)
            {
                _viewModel.SelectedFormat = radioButton.Content.ToString() ?? "4x6";
            }
        }

        private void Design_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.Tag is Design design)
            {
                _viewModel.SelectedDesign = design;
            }
        }
    }
}

