using SSHminator.Core.Models;
using SSHminator.Core.Security;
using SSHminator.Core.Services;
using Xunit;

namespace SSHminator.Core.Tests;

public sealed class CoreTests
{
    [Fact]
    public void DefaultPorts_MatchProtocols()
    {
        Assert.Equal(22, ConnectionEntry.GetDefaultPort(ConnectionProtocol.Ssh));
        Assert.Equal(3389, ConnectionEntry.GetDefaultPort(ConnectionProtocol.Rdp));
    }

    [Fact]
    public void ValidateConnection_RejectsMissingFieldsAndBadPort()
    {
        var invalid = new ConnectionEntry { Name = "", Host = "10.0.0.1", Port = 22, Username = "root" };
        Assert.False(ConnectionValidator.ValidateConnection(invalid).IsValid);

        var badPort = new ConnectionEntry { Name = "Srv", Host = "10.0.0.1", Port = 70000, Username = "root" };
        Assert.False(ConnectionValidator.ValidateConnection(badPort).IsValid);

        var valid = new ConnectionEntry { Name = "Web01", Host = "10.0.0.1", Port = 2222, Username = "admin" };
        Assert.True(ConnectionValidator.ValidateConnection(valid).IsValid);

        var emptyCredsSsh = new ConnectionEntry { Name = "PromptSSH", Host = "10.0.0.5", Port = 22, Username = "" };
        Assert.True(ConnectionValidator.ValidateConnection(emptyCredsSsh).IsValid);

        var emptyCredsRdp = new ConnectionEntry { Name = "PromptRDP", Protocol = ConnectionProtocol.Rdp, Host = "10.0.0.6", Port = 3389, Username = "" };
        Assert.True(ConnectionValidator.ValidateConnection(emptyCredsRdp).IsValid);
    }

    [Fact]
    public void FolderTree_CycleDetectionAndRecursiveDelete()
    {
        var ws = new WorkspaceData();
        var root = new ConnectionFolder { Name = "Producción" };
        var child = new ConnectionFolder { Name = "Linux", ParentFolderId = root.Id };
        var other = new ConnectionFolder { Name = "Clientes" };
        ws.Folders.AddRange(new[] { root, child, other });

        var conn1 = new ConnectionEntry { Name = "app01", FolderId = child.Id, Host = "10.0.1.1", Username = "ubuntu" };
        var conn2 = new ConnectionEntry { Name = "dc01", FolderId = other.Id, Host = "10.0.2.1", Protocol = ConnectionProtocol.Rdp, Port = 3389, Username = "Administrator" };
        ws.Connections.AddRange(new[] { conn1, conn2 });

        Assert.True(ConnectionValidator.WouldCreateCycle(ws, root.Id, child.Id));
        Assert.True(ConnectionValidator.WouldCreateCycle(ws, root.Id, root.Id));
        Assert.False(ConnectionValidator.WouldCreateCycle(ws, root.Id, other.Id));
        Assert.Equal("Producción / Linux", ConnectionValidator.GetFolderPathLabel(ws, child.Id));

        var (deletedFolders, deletedConns) = ConnectionValidator.DeleteFolderRecursive(ws, root.Id);
        Assert.Equal(2, deletedFolders);
        Assert.Equal(1, deletedConns);
        Assert.Single(ws.Folders);
        Assert.Single(ws.Connections);
    }

    [Fact]
    public void SearchConnections_MatchesNameHostUserFolderAndProtocol()
    {
        var ws = new WorkspaceData();
        var folder = new ConnectionFolder { Name = "DataCenter-AR" };
        ws.Folders.Add(folder);
        ws.Connections.Add(new ConnectionEntry { Name = "Nginx Edge", Host = "192.168.10.5", Username = "devops", FolderId = folder.Id, Protocol = ConnectionProtocol.Ssh });
        ws.Connections.Add(new ConnectionEntry { Name = "SQL Server", Host = "192.168.10.20", Username = "sa_admin", FolderId = folder.Id, Protocol = ConnectionProtocol.Rdp, Port = 3389 });

        Assert.Single(ConnectionValidator.SearchConnections(ws, "nginx"));
        Assert.Single(ConnectionValidator.SearchConnections(ws, "10.20"));
        Assert.Single(ConnectionValidator.SearchConnections(ws, "rdp"));
        Assert.Equal(2, ConnectionValidator.SearchConnections(ws, "DataCenter-AR").Count);
    }

    [Fact]
    public void PlainPortableSecretProtector_RoundTripsAndWarnsOnDpapiBlob()
    {
        var protector = new PlainPortableSecretProtector();
        var protectedVal = protector.Protect("s3cr3t!Clave#2026");

        Assert.StartsWith(PlainPortableSecretProtector.Prefix, protectedVal);
        Assert.True(protector.TryUnprotect(protectedVal, out var plain, out var warning));
        Assert.Equal("s3cr3t!Clave#2026", plain);
        Assert.Null(warning);

        Assert.False(protector.TryUnprotect("dpapi:AAAAAA==", out var empty, out var dpapiWarn));
        Assert.Equal(string.Empty, empty);
        Assert.NotNull(dpapiWarn);
    }

    [Fact]
    public void WorkspaceStore_SavesLoadsAndClampsSettings()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sshminator-test-{Guid.NewGuid():N}");
        try
        {
            var store = new WorkspaceStore(dir);
            var ws = new WorkspaceData();
            ws.Folders.Add(new ConnectionFolder { Name = "Lab" });
            ws.Connections.Add(new ConnectionEntry
            {
                Name = "Proxmox",
                Host = "10.10.10.1",
                Port = 22,
                Username = "root",
                SshVersion = SshProtocolVersion.Ssh1
            });
            store.SaveWorkspace(ws);

            var loaded = store.LoadWorkspace();
            Assert.Single(loaded.Folders);
            Assert.Single(loaded.Connections);
            Assert.Equal(SshProtocolVersion.Ssh1, loaded.Connections[0].SshVersion);

            store.SaveSettings(new AppSettings { Hotkey = "", WindowHeightPercent = 5.0, TerminalFontSize = 99 });
            var settings = store.LoadSettings();
            Assert.Equal("F12", settings.Hotkey);
            Assert.Equal(1.00, settings.WindowHeightPercent);
            Assert.Equal(28, settings.TerminalFontSize);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SshVersionWarning_OnlyForSsh1()
    {
        Assert.Null(ConnectionValidator.GetSshVersionWarning(SshProtocolVersion.Ssh2));
        Assert.NotNull(ConnectionValidator.GetSshVersionWarning(SshProtocolVersion.Ssh1));
    }

    [Fact]
    public void OrderFolders_SortsAscendingAndDescending()
    {
        var folders = new[]
        {
            new ConnectionFolder { Name = "Zeta", SortOrder = 0 },
            new ConnectionFolder { Name = "alfa", SortOrder = 1 },
            new ConnectionFolder { Name = "Beta", SortOrder = 2 }
        };

        var asc = ConnectionValidator.OrderFolders(folders, FolderSortDirection.NameAsc);
        Assert.Equal(new[] { "alfa", "Beta", "Zeta" }, asc.Select(f => f.Name));

        var desc = ConnectionValidator.OrderFolders(folders, FolderSortDirection.NameDesc);
        Assert.Equal(new[] { "Zeta", "Beta", "alfa" }, desc.Select(f => f.Name));
    }

    [Fact]
    public void CmdProfile_ValidatesWithoutHostAndPersistsBatchCommands()
    {
        var cmdEntry = new ConnectionEntry
        {
            Name = "Deploy Local",
            Protocol = ConnectionProtocol.Cmd,
            CmdWorkingDirectory = @"C:\Repos\App",
            CmdStartupCommands = "git status\r\nnpm run build"
        };

        Assert.True(ConnectionValidator.ValidateConnection(cmdEntry).IsValid);
        Assert.Equal(0, ConnectionEntry.GetDefaultPort(ConnectionProtocol.Cmd));
    }

    [Fact]
    public void TerminalThemes_ResolvesPresetsAndFallsBack()
    {
        Assert.Equal("#0D1117", TerminalThemes.Resolve("git-dark").Background);
        Assert.Equal("#FFFFFF", TerminalThemes.Resolve("git-light").Background);
        Assert.True(TerminalThemes.Resolve("git-light").IsLight);
        Assert.Equal("#2E3436", TerminalThemes.Resolve("tango").Background);
        Assert.Equal("midnight-slate", TerminalThemes.Resolve("unknown-theme").Id);
    }

    [Fact]
    public void AnsiSyntaxHighlighter_ColorsCiscoAndPreservesExistingAnsi()
    {
        var cisco = "Gi2/0/20  to FWB-ETH1  connected  trunk  a-full  a-1000\r\n" +
                    "Gi2/0/21  disabled  198.51.100.10\r\n" +
                    "Gi2/0/17  notconnect  600";

        var highlighted = SSHminator.Core.SSH.AnsiSyntaxHighlighter.HighlightIfPlain(cisco);
        Assert.Contains("\x1b[36mGi2/0/20\x1b[0m", highlighted);
        Assert.Contains("\x1b[32mconnected\x1b[0m", highlighted);
        Assert.Contains("\x1b[31mdisabled\x1b[0m", highlighted);
        Assert.Contains("\x1b[33mnotconnect\x1b[0m", highlighted);
        Assert.Contains("\x1b[94m198.51.100.10\x1b[0m", highlighted);

        // Existing ANSI output from Linux must remain untouched
        var alreadyColored = "\x1b[32mubuntu@host\x1b[0m:~$ ";
        Assert.Equal(alreadyColored, SSHminator.Core.SSH.AnsiSyntaxHighlighter.HighlightIfPlain(alreadyColored));

        // Single-keystroke echo must remain untouched
        Assert.Equal("a", SSHminator.Core.SSH.AnsiSyntaxHighlighter.HighlightIfPlain("a"));
    }

    [Fact]
    public void CertificateInspector_ParsesPemAndExtractsFieldsAndSha256()
    {
        Assert.True(CertificateInspector.IsCertificateFileName("server.pem"));
        Assert.True(CertificateInspector.IsCertificateFileName("ca.CRT"));
        Assert.True(CertificateInspector.IsCertificateFileName("cert.cer"));
        Assert.False(CertificateInspector.IsCertificateFileName("config.txt"));

        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var req = new System.Security.Cryptography.X509Certificates.CertificateRequest(
            "CN=*.sshminator.local, O=SSHminator Lab",
            rsa,
            System.Security.Cryptography.HashAlgorithmName.SHA256,
            System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var pem = cert.ExportCertificatePem();
        var info = CertificateInspector.Parse(System.Text.Encoding.UTF8.GetBytes(pem));

        Assert.Equal("*.sshminator.local", info.SubjectCommonName);
        Assert.Equal("SSHminator Lab", info.SubjectOrganization);
        Assert.Equal("<No forma parte del certificado>", info.SubjectOrganizationalUnit);
        Assert.True(info.IsCurrentlyValid);
        Assert.Equal(64, info.Sha256Thumbprint.Length);
        Assert.Equal(64, info.PublicKeySha256.Length);
        Assert.NotEmpty(info.FieldTree);
        Assert.NotEmpty(info.HierarchyRoots);
    }

    [Fact]
    public void SftpHelpers_CombineAndParentPathsWork()
    {
        Assert.Equal("/etc/nginx/nginx.conf", SSHminator.Core.SSH.SftpSessionService.CombineUnixPath("/etc/nginx", "nginx.conf"));
        Assert.Equal("/var", SSHminator.Core.SSH.SftpSessionService.CombineUnixPath("/", "var"));
        Assert.Equal("/etc", SSHminator.Core.SSH.SftpSessionService.GetParentUnixPath("/etc/nginx"));
        Assert.Equal("/", SSHminator.Core.SSH.SftpSessionService.GetParentUnixPath("/etc"));
        Assert.Equal("1.5 KB", SSHminator.Core.SSH.SftpItemInfo.FormatSize(1536));
    }

    [Fact]
    public void MoveFolderAndConnection_UpdatesParentAndPreventsCycles()
    {
        var ws = new WorkspaceData();
        var rootA = new ConnectionFolder { Name = "Servidores" };
        var child = new ConnectionFolder { Name = "Linux", ParentFolderId = rootA.Id };
        var rootB = new ConnectionFolder { Name = "Switches" };
        ws.Folders.AddRange(new[] { rootA, child, rootB });

        var ssh = new ConnectionEntry { Name = "web01", Protocol = ConnectionProtocol.Ssh, Host = "10.0.0.1", FolderId = rootA.Id };
        var rdp = new ConnectionEntry { Name = "dc01", Protocol = ConnectionProtocol.Rdp, Host = "10.0.0.2", FolderId = null };
        ws.Connections.AddRange(new[] { ssh, rdp });

        // Cannot move parent into its own child or itself
        Assert.False(ConnectionValidator.MoveFolder(ws, rootA.Id, child.Id));
        Assert.False(ConnectionValidator.MoveFolder(ws, rootA.Id, rootA.Id));

        // Move folder into rootB, then back to root (null)
        Assert.True(ConnectionValidator.MoveFolder(ws, child.Id, rootB.Id));
        Assert.Equal(rootB.Id, child.ParentFolderId);
        Assert.True(ConnectionValidator.MoveFolder(ws, child.Id, null));
        Assert.Null(child.ParentFolderId);

        // Move SSH and RDP connections between folders and root
        Assert.True(ConnectionValidator.MoveConnection(ws, ssh.Id, rootB.Id));
        Assert.Equal(rootB.Id, ssh.FolderId);
        Assert.True(ConnectionValidator.MoveConnection(ws, rdp.Id, rootA.Id));
        Assert.Equal(rootA.Id, rdp.FolderId);
        Assert.True(ConnectionValidator.MoveConnection(ws, ssh.Id, null));
        Assert.Null(ssh.FolderId);
    }
}
