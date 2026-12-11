using System.Diagnostics;
using System.Text;

namespace PagefileManager;

internal sealed class MainForm : Form
{
    private readonly RadioButton _automatic = new()
    {
        Text = "Автоматически управлять файлом подкачки (рекомендуется)",
        AutoSize = true,
        Checked = true
    };

    private readonly RadioButton _custom = new()
    {
        Text = "Задать размер вручную",
        AutoSize = true
    };

    private readonly ComboBox _drive = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Width = 340
    };

    private readonly NumericUpDown _initialSize = new()
    {
        Minimum = 128,
        Maximum = 1_048_576,
        Value = 4096,
        ThousandsSeparator = true,
        Width = 130
    };

    private readonly NumericUpDown _maximumSize = new()
    {
        Minimum = 128,
        Maximum = 1_048_576,
        Value = 8192,
        ThousandsSeparator = true,
        Width = 130
    };

    private readonly Button _apply = new()
    {
        Text = "Применить",
        AutoSize = true
    };

    public MainForm()
    {
        Text = "Настройка файла подкачки";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(570, 360);
        Font = new Font("Segoe UI", 9F);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 7
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "Файл подкачки — дисковая память, которой Windows управляет самостоятельно. " +
                   "Это не заменяет ОЗУ: при активном использовании файла подкачки система может замедлиться.",
            AutoSize = true,
            MaximumSize = new Size(520, 0),
            Margin = new Padding(0, 0, 0, 16)
        }, 0, 0);

        layout.Controls.Add(_automatic, 0, 1);
        layout.Controls.Add(_custom, 0, 2);

        var settings = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(22, 8, 0, 10)
        };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        settings.Controls.Add(new Label { Text = "Диск:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        settings.Controls.Add(_drive, 1, 0);
        settings.Controls.Add(new Label { Text = "Начальный размер (МБ):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        settings.Controls.Add(_initialSize, 1, 1);
        settings.Controls.Add(new Label { Text = "Максимальный размер (МБ):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        settings.Controls.Add(_maximumSize, 1, 2);
        layout.Controls.Add(settings, 0, 3);

        layout.Controls.Add(new Label
        {
            Text = "Ручной режим отключает автоматическое управление Windows. Другие уже настроенные " +
                   "файлы подкачки не удаляются. Настройки вступят в силу после перезагрузки.",
            AutoSize = true,
            MaximumSize = new Size(520, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 8, 0, 10)
        }, 0, 4);

        _apply.Anchor = AnchorStyles.Right;
        layout.Controls.Add(_apply, 0, 6);

        foreach (var drive in DriveInfo.GetDrives().Where(IsUsableFixedDrive))
        {
            var freeGb = drive.AvailableFreeSpace / 1024d / 1024 / 1024;
            _drive.Items.Add(new DriveChoice(drive.RootDirectory.FullName, $"{drive.Name} — свободно {freeGb:N1} ГБ"));
        }

        if (_drive.Items.Count > 0)
            _drive.SelectedIndex = 0;
        else
            _drive.Enabled = false;

        _automatic.CheckedChanged += (_, _) => UpdateControls();
        _custom.CheckedChanged += (_, _) => UpdateControls();
        _apply.Click += ApplySettings;
        UpdateControls();
    }

    private static bool IsUsableFixedDrive(DriveInfo drive)
    {
        try
        {
            return drive.IsReady &&
                   drive.DriveType == DriveType.Fixed &&
                   drive.RootDirectory.FullName.Length >= 3 &&
                   char.IsAsciiLetter(drive.RootDirectory.FullName[0]);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void UpdateControls()
    {
        var enabled = _custom.Checked;
        _drive.Enabled = enabled && _drive.Items.Count > 0;
        _initialSize.Enabled = enabled;
        _maximumSize.Enabled = enabled;
        _apply.Enabled = !enabled || _drive.SelectedItem is DriveChoice;
    }

    private void ApplySettings(object? sender, EventArgs e)
    {
        var script = BuildPowerShellScript();
        if (script is null)
            return;

        var encodedScript = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-EncodedCommand");
        startInfo.ArgumentList.Add(encodedScript);

        try
        {
            Process.Start(startInfo);
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Не удалось запустить настройку: {ex.Message}", "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        MessageBox.Show(this,
            "Windows запросит права администратора. После выполнения команды перезагрузите компьютер, " +
            "чтобы применить настройки.",
            "Настройка запущена", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private string? BuildPowerShellScript()
    {
        var prefix = """
            $ErrorActionPreference = 'Stop'
            Add-Type -AssemblyName System.Windows.Forms
            try {
                $computer = Get-CimInstance -ClassName Win32_ComputerSystem
            """;

        string operation;
        if (_automatic.Checked)
        {
            operation = """
                    Set-CimInstance -InputObject $computer -Property @{ AutomaticManagedPagefile = $true } | Out-Null
                """;
        }
        else
        {
            if (_drive.SelectedItem is not DriveChoice choice)
            {
                MessageBox.Show(this, "Выберите диск.", "Нет диска",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            var initial = decimal.ToInt32(_initialSize.Value);
            var maximum = decimal.ToInt32(_maximumSize.Value);
            if (initial > maximum)
            {
                MessageBox.Show(this, "Начальный размер не может превышать максимальный.",
                    "Некорректный размер", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            var driveLetter = char.ToUpperInvariant(choice.Root[0]);
            operation = $$"""
                    Set-CimInstance -InputObject $computer -Property @{ AutomaticManagedPagefile = $false } | Out-Null
                    $pagefilePath = '{{driveLetter}}:\pagefile.sys'
                    $setting = Get-CimInstance -ClassName Win32_PageFileSetting -Filter "Name='$pagefilePath'"
                    if ($null -eq $setting) {
                        New-CimInstance -ClassName Win32_PageFileSetting -Property @{ Name = $pagefilePath; InitialSize = {{initial}}; MaximumSize = {{maximum}} } | Out-Null
                    } else {
                        Set-CimInstance -InputObject $setting -Property @{ InitialSize = {{initial}}; MaximumSize = {{maximum}} } | Out-Null
                    }
                """;
        }

        var successText = _automatic.Checked
            ? "Автоматическое управление файлом подкачки включено."
            : "Размер файла подкачки сохранен.";
        return prefix + "\n" + operation + $$"""
                [System.Windows.Forms.MessageBox]::Show('{{successText}} Перезагрузите компьютер, чтобы применить изменения.',
                    'Готово', [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Information) | Out-Null
            } catch {
                [System.Windows.Forms.MessageBox]::Show($_.Exception.Message, 'Не удалось изменить файл подкачки',
                    [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
                exit 1
            }
            """;
    }

    private sealed record DriveChoice(string Root, string Display)
    {
        public override string ToString() => Display;
    }
}
