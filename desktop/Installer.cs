using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class Installer
{
    [STAThread]
    private static int Main()
    {
        Application.EnableVisualStyles();
        try
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var installDirectory = Path.Combine(localAppData, "Programs", "KingLegacyStock");
            var legacyInstallDirectory = Path.Combine(localAppData, "KingLegacyStock");
            if (File.Exists(Path.Combine(legacyInstallDirectory, "KingLegacyStock.Desktop.exe")))
                installDirectory = legacyInstallDirectory;

            if (Process.GetProcessesByName("KingLegacyStock.Desktop").Length > 0)
            {
                MessageBox.Show(
                    "กรุณาปิด King Legacy Stock ก่อนติดตั้งหรืออัปเดต แล้วเปิดตัวติดตั้งอีกครั้ง.\n\n"
                        + "Close King Legacy Stock before installing or updating, then run the installer again.",
                    "ปิดโปรแกรมก่อน / Close the app first",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 0;
            }

            using (var folderDialog = new FolderBrowserDialog())
            {
                folderDialog.Description = "เลือกโฟลเดอร์หลักสำหรับ King Legacy Stock / "
                    + "Choose the parent folder for King Legacy Stock";
                folderDialog.SelectedPath = Path.GetDirectoryName(installDirectory);
                if (folderDialog.ShowDialog() != DialogResult.OK) return 0;
                if (string.IsNullOrWhiteSpace(folderDialog.SelectedPath))
                {
                    throw new InvalidOperationException(
                        "กรุณาเลือกโฟลเดอร์ติดตั้ง / Please choose an installation folder.");
                }
                installDirectory = Path.Combine(folderDialog.SelectedPath, "KingLegacyStock");
            }

            var isUpdate = File.Exists(Path.Combine(installDirectory, "KingLegacyStock.Desktop.exe"));
            var action = isUpdate ? "อัปเดต / Update" : "ติดตั้ง / Install";
            var choice = MessageBox.Show(
                action + " King Legacy Stock ในโฟลเดอร์นี้หรือไม่?\n"
                    + installDirectory + "\n\n"
                    + "Continue with this installation folder?",
                action + " King Legacy Stock",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (choice != DialogResult.Yes) return 0;

            Directory.CreateDirectory(installDirectory);
            var webRoot = Path.Combine(installDirectory, "wwwroot");
            if (Directory.Exists(webRoot)) Directory.Delete(webRoot, true);
            using (var payload = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("KingLegacyStock.Desktop.zip"))
            {
                if (payload == null) throw new InvalidOperationException("ไม่พบไฟล์โปรแกรมที่ใช้ติดตั้ง");
                using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
                {
                    var root = Path.GetFullPath(installDirectory).TrimEnd(Path.DirectorySeparatorChar)
                        + Path.DirectorySeparatorChar;
                    foreach (var entry in archive.Entries)
                    {
                        var destination = Path.GetFullPath(Path.Combine(installDirectory, entry.FullName));
                        if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("พบรายการไฟล์ติดตั้งที่ไม่ปลอดภัย");
                        if (entry.Name.Length == 0)
                        {
                            Directory.CreateDirectory(destination);
                            continue;
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        using (var input = entry.Open())
                        using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write))
                            input.CopyTo(output);
                    }
                }
            }

            var applicationPath = Path.Combine(installDirectory, "KingLegacyStock.Desktop.exe");
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("ไม่สามารถสร้างทางลัดใน Start Menu ได้");
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic shortcut = shell.CreateShortcut(Path.Combine(programs, "King Legacy Stock.lnk"));
            shortcut.TargetPath = applicationPath;
            shortcut.WorkingDirectory = installDirectory;
            shortcut.Description = "King Legacy Stock";
            shortcut.Save();

            Process.Start(new ProcessStartInfo(applicationPath)
            {
                WorkingDirectory = installDirectory,
                UseShellExecute = true,
            });
            MessageBox.Show(
                isUpdate
                    ? "อัปเดตสำเร็จแล้ว เปิดโปรแกรมได้จาก Start Menu.\n\n"
                        + "Update complete. Open the app from the Start Menu."
                    : "ติดตั้งสำเร็จแล้ว เปิดโปรแกรมได้จาก Start Menu.\n\n"
                        + "Installation complete. Open the app from the Start Menu.",
                isUpdate ? "อัปเดตสำเร็จ / Update complete" : "ติดตั้งสำเร็จ / Installation complete",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return 0;
        }
        catch (IOException error)
        {
            MessageBox.Show(
                "ติดตั้งหรืออัปเดตไม่สำเร็จ / Installation or update failed: " + error.Message,
                "King Legacy Stock",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
        catch (UnauthorizedAccessException error)
        {
            MessageBox.Show(
                "ติดตั้งหรืออัปเดตไม่สำเร็จ / Installation or update failed: " + error.Message,
                "King Legacy Stock",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
        catch (InvalidOperationException error)
        {
            MessageBox.Show(
                "ติดตั้งหรืออัปเดตไม่สำเร็จ / Installation or update failed: " + error.Message,
                "King Legacy Stock",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            MessageBox.Show(
                "ติดตั้งหรืออัปเดตไม่สำเร็จ / Installation or update failed: " + error.Message,
                "King Legacy Stock",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }
}
