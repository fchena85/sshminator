using Avalonia.Controls;
using Avalonia.Media;
using SSHminator.Core.Security;

namespace SSHminator.Desktop.Views;

public partial class CertificateViewerDialog : Window
{
    public CertificateViewerDialog() : this("cert.pem", new CertificateInfo()) { }

    public CertificateViewerDialog(string fileName, CertificateInfo info)
    {
        InitializeComponent();
        Title = $"Certificado - {fileName}";

        TxtCertTitle.Text = fileName;
        TxtValidityBadge.Text = info.IsCurrentlyValid ? "✓ Certificado vigente" : "⚠ Certificado vencido o aún no válido";
        TxtValidityBadge.Foreground = Brush.Parse(info.IsCurrentlyValid ? "#4ADE80" : "#FBBF24");

        TxtIssuedTo.Text = string.IsNullOrWhiteSpace(info.SubjectFull) ? info.SubjectCommonName : info.SubjectFull;
        TxtIssuedBy.Text = string.IsNullOrWhiteSpace(info.IssuerFull) ? info.IssuerCommonName : info.IssuerFull;
        TxtValidityDates.Text = $"Desde {info.NotBefore:yyyy-MM-dd HH:mm} UTC hasta {info.NotAfter:yyyy-MM-dd HH:mm} UTC";
        TxtThumbprint.Text = info.Sha256Thumbprint;

        FieldsList.ItemsSource = info.FieldTree;
        FieldsList.SelectionChanged += (_, _) =>
        {
            if (FieldsList.SelectedItem is CertificateFieldItem item)
                TxtFieldDetail.Text = item.Value;
        };
        if (info.FieldTree.Count > 0)
            FieldsList.SelectedIndex = 0;

        ChainTree.ItemsSource = info.HierarchyRoots;
        TxtChainStatus.Text = info.IsCurrentlyValid ? "Certificado vigente" : "Certificado vencido o fuera de vigencia";

        BtnClose.Click += (_, _) => Close();
    }
}
