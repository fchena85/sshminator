using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SSHminator.App.Interop;
using SSHminator.Core.Security;

namespace SSHminator.App.Views;

public partial class CertificateViewerDialog : Window
{
    private readonly CertificateInfo _rootInfo;

    public CertificateViewerDialog(string fileName, CertificateInfo info)
    {
        InitializeComponent();
        _rootInfo = info;
        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        Title = $"Visor de certificados: {info.SubjectCommonName}";
        HeaderTitle.Text = $"Visor de certificados: {info.SubjectCommonName}";
        FileNameText.Text = fileName;

        BindInfo(info);
        HierarchyTree.ItemsSource = info.HierarchyRoots;
        SwitchTab(isGeneral: true);
    }

    private void BindInfo(CertificateInfo info)
    {
        var es = CultureInfo.GetCultureInfo("es-AR");
        IssuedToCn.Text = info.SubjectCommonName;
        IssuedToO.Text = info.SubjectOrganization;
        IssuedToOu.Text = info.SubjectOrganizationalUnit;

        IssuedByCn.Text = info.IssuerCommonName;
        IssuedByO.Text = info.IssuerOrganization;
        IssuedByOu.Text = info.IssuerOrganizationalUnit;

        NotBeforeText.Text = info.NotBefore.ToString("dddd, d 'de' MMMM 'de' yyyy, H:mm:ss", es);
        NotAfterText.Text = info.NotAfter.ToString("dddd, d 'de' MMMM 'de' yyyy, H:mm:ss", es);

        CertSha256Text.Text = info.Sha256Thumbprint;
        PubSha256Text.Text = info.PublicKeySha256;

        ValidityBadge.Background = info.IsCurrentlyValid
            ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 16, 185, 129))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 244, 63, 94));
        ValidityBadgeText.Foreground = info.IsCurrentlyValid
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 211, 153))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(253, 164, 175));
        ValidityBadgeText.Text = info.IsCurrentlyValid ? "VIGENTE" : "VENCIDO";

        FieldsTree.ItemsSource = info.FieldTree;
        FieldValueBox.Text = string.Empty;
    }

    private void SwitchTab(bool isGeneral)
    {
        GeneralPanel.Visibility = isGeneral ? Visibility.Visible : Visibility.Collapsed;
        DetailsPanel.Visibility = isGeneral ? Visibility.Collapsed : Visibility.Visible;

        var activeBg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 45, 74));
        var activeFg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(125, 211, 252));
        var inactiveBg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(19, 28, 47));
        var inactiveFg = new SolidColorBrush(System.Windows.Media.Color.FromRgb(143, 161, 189));

        GeneralTabBtn.Background = isGeneral ? activeBg : inactiveBg;
        GeneralTabBtn.Foreground = isGeneral ? activeFg : inactiveFg;
        DetailsTabBtn.Background = !isGeneral ? activeBg : inactiveBg;
        DetailsTabBtn.Foreground = !isGeneral ? activeFg : inactiveFg;

        GeneralTabBtn.Template = CreateTabBtnTemplate();
        DetailsTabBtn.Template = CreateTabBtnTemplate();
    }

    private static ControlTemplate CreateTabBtnTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        border.AppendChild(cp);
        return new ControlTemplate(typeof(System.Windows.Controls.Button)) { VisualTree = border };
    }

    private void GeneralTab_Click(object sender, RoutedEventArgs e) => SwitchTab(isGeneral: true);
    private void DetailsTab_Click(object sender, RoutedEventArgs e) => SwitchTab(isGeneral: false);

    private void HierarchyTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is CertificateHierarchyNode node)
        {
            FieldsTree.ItemsSource = node.Info.FieldTree;
            FieldValueBox.Text = string.Empty;
        }
    }

    private void FieldsTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is CertificateFieldItem item)
            FieldValueBox.Text = item.Value;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
