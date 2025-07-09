namespace HMI_TemperatureControl
{
    public partial class MainPage : ContentPage
    {
        private readonly TemperatureViewModel _viewModel;

        public MainPage(TemperatureViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            BindingContext = _viewModel;
        }
    }
}
