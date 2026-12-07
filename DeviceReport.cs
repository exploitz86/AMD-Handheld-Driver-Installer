using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Management;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AMDHandheldDriverInstaller
{
    internal sealed class DeviceReportGpu
    {
        internal string Name, Manufacturer, ProblemCode, DriverVersion, DriverProvider, DriverSigned;
        internal readonly List<string> HardwareIds = new List<string>();
        internal readonly List<string> CompatibleIds = new List<string>();
    }

    internal sealed class DeviceReportSnapshot
    {
        internal string AppVersion, Manufacturer, Product, Family, SystemVersion;
        internal string WindowsName, WindowsVersion, WindowsBuild, WindowsArchitecture;
        internal readonly List<string> Processors = new List<string>();
        internal readonly List<DeviceReportGpu> Gpus = new List<DeviceReportGpu>();
    }

    internal static class DeviceReport
    {
        const string PciIdPart = @"(?:VEN_[0-9A-F]{4}|DEV_[0-9A-F]{4}|SUBSYS_[0-9A-F]{8}|REV_[0-9A-F]{2}|CC_[0-9A-F]{4}(?:[0-9A-F]{2})?|DT_[0-9A-F]+)";
        static readonly Regex PciId = new Regex(@"^PCI\\" + PciIdPart + "(?:&" + PciIdPart + ")*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Value(ManagementBaseObject item, string name)
        {
            object value = item[name];
            return value == null ? "" : Convert.ToString(value);
        }

        static void AddIds(List<string> destination, object value)
        {
            string[] ids = value as string[];
            if (ids != null) destination.AddRange(ids);
        }

        internal static string Collect()
        {
            DeviceReportSnapshot snapshot = new DeviceReportSnapshot();
            snapshot.AppVersion = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            snapshot.Manufacturer = MainForm.BiosValue("SystemManufacturer");
            snapshot.Product = MainForm.BiosValue("SystemProductName");
            snapshot.Family = MainForm.BiosValue("SystemFamily");
            snapshot.SystemVersion = MainForm.BiosValue("SystemVersion");

            using (ManagementObjectSearcher search = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
            using (ManagementObjectCollection processors = search.Get())
                foreach (ManagementObject processor in processors)
                    using (processor) snapshot.Processors.Add(Value(processor, "Name"));

            using (ManagementObjectSearcher search = new ManagementObjectSearcher(
                "SELECT Caption, Version, BuildNumber, OSArchitecture FROM Win32_OperatingSystem"))
            using (ManagementObjectCollection systems = search.Get())
                foreach (ManagementObject system in systems)
                    using (system)
                    {
                        snapshot.WindowsName = Value(system, "Caption");
                        snapshot.WindowsVersion = Value(system, "Version");
                        snapshot.WindowsBuild = Value(system, "BuildNumber");
                        snapshot.WindowsArchitecture = Value(system, "OSArchitecture");
                    }

            Dictionary<string, List<DeviceReportGpu>> drivers = new Dictionary<string, List<DeviceReportGpu>>(StringComparer.OrdinalIgnoreCase);
            using (ManagementObjectSearcher search = new ManagementObjectSearcher(
                "SELECT DeviceID, DriverVersion, DriverProviderName, IsSigned FROM Win32_PnPSignedDriver WHERE DeviceClass = 'DISPLAY'"))
            using (ManagementObjectCollection records = search.Get())
                foreach (ManagementObject record in records)
                    using (record)
                    {
                        string id = Value(record, "DeviceID");
                        if (id.Length == 0) continue;
                        if (!drivers.ContainsKey(id)) drivers.Add(id, new List<DeviceReportGpu>());
                        drivers[id].Add(new DeviceReportGpu {
                            DriverVersion = Value(record, "DriverVersion"),
                            DriverProvider = Value(record, "DriverProviderName"),
                            DriverSigned = Value(record, "IsSigned")
                        });
                    }

            using (ManagementObjectSearcher search = new ManagementObjectSearcher(
                "SELECT Name, Manufacturer, PNPDeviceID, HardwareID, CompatibleID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE PNPClass = 'Display' AND Present = TRUE"))
            using (ManagementObjectCollection devices = search.Get())
                foreach (ManagementObject device in devices)
                    using (device)
                    {
                        DeviceReportGpu gpu = new DeviceReportGpu {
                            Name = Value(device, "Name"),
                            Manufacturer = Value(device, "Manufacturer"),
                            ProblemCode = Value(device, "ConfigManagerErrorCode")
                        };
                        AddIds(gpu.HardwareIds, device["HardwareID"]);
                        AddIds(gpu.CompatibleIds, device["CompatibleID"]);
                        List<DeviceReportGpu> matches;
                        if (drivers.TryGetValue(Value(device, "PNPDeviceID"), out matches))
                        {
                            if (matches.Count == 1)
                            {
                                gpu.DriverVersion = matches[0].DriverVersion;
                                gpu.DriverProvider = matches[0].DriverProvider;
                                gpu.DriverSigned = matches[0].DriverSigned;
                            }
                            else gpu.DriverVersion = "Unavailable (multiple driver records)";
                        }
                        snapshot.Gpus.Add(gpu);
                    }
            return Format(snapshot);
        }

        static string Clean(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return "Unavailable";
            StringBuilder result = new StringBuilder();
            foreach (char c in value.Trim()) result.Append(Char.IsControl(c) ? ' ' : c);
            return result.ToString();
        }

        static void AddField(StringBuilder report, string name, string value)
        {
            report.Append(name).Append(": ").AppendLine(Clean(value));
        }

        static void AddIdList(StringBuilder report, string label, IEnumerable<string> ids)
        {
            report.AppendLine(label + ":");
            int included = 0, omitted = 0;
            foreach (string id in ids)
            {
                if (id != null && PciId.IsMatch(id))
                {
                    report.Append("  ").AppendLine(id);
                    included++;
                }
                else omitted++;
            }
            if (included == 0) report.AppendLine("  No PCI IDs reported");
            if (omitted > 0) report.AppendLine("  Non-PCI or malformed IDs omitted: " + omitted);
        }

        internal static string Format(DeviceReportSnapshot snapshot)
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("AMD Handheld Driver Installer - device information");
            report.AppendLine("Review this report before sharing. Device instance IDs and serial numbers are not included intentionally.");
            report.AppendLine();
            AddField(report, "App version", snapshot.AppVersion);
            AddField(report, "System manufacturer", snapshot.Manufacturer);
            AddField(report, "System product", snapshot.Product);
            AddField(report, "System family", snapshot.Family);
            AddField(report, "System version", snapshot.SystemVersion);
            if (snapshot.Processors.Count == 0) AddField(report, "Processor", null);
            foreach (string processor in snapshot.Processors) AddField(report, "Processor", processor);
            AddField(report, "Windows edition", snapshot.WindowsName);
            AddField(report, "Windows version", snapshot.WindowsVersion);
            AddField(report, "Windows build", snapshot.WindowsBuild);
            AddField(report, "Windows architecture", snapshot.WindowsArchitecture);
            report.AppendLine();
            report.AppendLine("Present display adapters: " + snapshot.Gpus.Count);
            for (int i = 0; i < snapshot.Gpus.Count; i++)
            {
                DeviceReportGpu gpu = snapshot.Gpus[i];
                report.AppendLine().AppendLine("Display adapter " + (i + 1));
                AddField(report, "Name", gpu.Name);
                AddField(report, "Manufacturer", gpu.Manufacturer);
                AddField(report, "Windows device problem code", gpu.ProblemCode);
                AddField(report, "Driver version", gpu.DriverVersion);
                AddField(report, "Driver provider", gpu.DriverProvider);
                AddField(report, "Driver signed", gpu.DriverSigned);
                AddIdList(report, "Hardware IDs", gpu.HardwareIds);
                AddIdList(report, "Compatible IDs", gpu.CompatibleIds);
            }
            return report.ToString();
        }
    }

    internal sealed class DeviceReportPreview : Form
    {
        readonly TextBox reportText;

        internal DeviceReportPreview(string report)
        {
            Text = "Review device information";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 580);
            MinimumSize = new Size(560, 400);
            BackColor = UI.Bg;
            ForeColor = UI.Fg;
            Font = new Font("Segoe UI", 9.5f);
            MinimizeBox = false;
            MaximizeBox = false;

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(16);
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            Controls.Add(layout);

            Label notice = new Label();
            notice.Dock = DockStyle.Fill;
            notice.Text = "Review and edit the information below before saving or sharing it. " +
                "The report is saved only to a location you choose; nothing is uploaded. " +
                "GitHub issues may be public.";
            layout.Controls.Add(notice, 0, 0);

            reportText = new TextBox();
            reportText.Multiline = true;
            reportText.ScrollBars = ScrollBars.Both;
            reportText.WordWrap = false;
            reportText.Dock = DockStyle.Fill;
            reportText.Font = new Font("Consolas", 9f);
            reportText.BackColor = UI.Card;
            reportText.ForeColor = UI.Fg;
            reportText.Text = report;
            layout.Controls.Add(reportText, 0, 1);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.WrapContents = false;
            layout.Controls.Add(buttons, 0, 2);
            Button cancel = new Button();
            cancel.Text = "Cancel";
            cancel.Size = new Size(110, 36);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.FlatAppearance.BorderSize = 0;
            cancel.FlatAppearance.MouseOverBackColor = UI.Btn2Hover;
            cancel.UseVisualStyleBackColor = false;
            cancel.BackColor = UI.Btn2;
            cancel.ForeColor = UI.Fg;
            buttons.Controls.Add(cancel);
            Button save = new Button();
            save.Text = "Save report...";
            save.Size = new Size(130, 36);
            save.FlatStyle = FlatStyle.Flat;
            save.FlatAppearance.BorderSize = 0;
            save.FlatAppearance.MouseOverBackColor = UI.PrimaryHover;
            save.UseVisualStyleBackColor = false;
            save.BackColor = UI.Primary;
            save.ForeColor = UI.Fg;
            save.Click += delegate { SaveReport(); };
            buttons.Controls.Add(save);
            CancelButton = cancel;
        }

        void SaveReport()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Save device information";
                dialog.Filter = "Text file (*.txt)|*.txt";
                dialog.FileName = "AMD-handheld-device-info.txt";
                dialog.OverwritePrompt = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, reportText.Text, new UTF8Encoding(false));
                    MessageBox.Show(this, "Report saved locally. Review it before sharing.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not save the report.\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
