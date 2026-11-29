using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("太空杀分辨率切换工具 / Super Sus Resolution Tool")]
[assembly: AssemblyDescription("太空杀(国服) / Super Sus(国际服) 分辨率修改工具")]
[assembly: AssemblyProduct("SpacePartyTool")]
[assembly: AssemblyCompany("spaceparty_Resolution_change")]
[assembly: AssemblyCopyright("Copyright (C) 2026")]
// Release version: update this block for each published build.
// Release version: update this block for each published build.
[assembly: AssemblyVersion("5.0.0.0")]
[assembly: AssemblyFileVersion("5.0.0.0")]
[assembly: AssemblyInformationalVersion("5.0")]

namespace SpacePartyTool
{
    static class Program
    {
        static string configFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini");

        static bool isEnglish = false;
        static bool isIntlServer = false;

        // AppMode: 0 = 每次启动弹窗选择服务器，1 = 记住上次选择（未选过时按语言默认：英文→国际服，中文→国服）
        static int appMode = 0;

        // lastServer: -1 = 从未选择，0 = 国服，1 = 国际服（仅 AppMode=1 时生效）
        static int lastServer = -1;

        static string regPathCN = @"SOFTWARE\je\太空杀spaceparty.cn";
        static string regPathIntl = @"SOFTWARE\je\Super Sus";
        
        static string currentRegPath = "";
        static List<string> currentCnRegPaths = new List<string>();
        static string currentBackupFile = "";
        static string currentPresetFile = "";

        static string appTitle = "";
        static string appPrefix = "";

        static Form form;
        static Label lblStatus;
        static Label lblTitle;
        static Button btn1, btn2, btn3;
        static Label lblLangSwitch;
        static Label lblServerSwitch;

        static FlowLayoutPanel presetPanel;
        static Form presetWindow;

        // Release version shown in the UI and used for update checks.
        static string currentVersion = "5.0";
        static string versionUrl = "https://ghproxy.net/https://raw.githubusercontent.com/114514imageset/spaceparty_Resolution_change/main/Version.txt";
        static string updateUrl = "https://github.com/114514imageset/spaceparty_Resolution_change/releases";

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);
        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern IntPtr LoadCursorFromFile(string lpFileName);

        static Cursor myCustomDefault = Cursors.Default;
        static Cursor myCustomHand = Cursors.Hand;

        public class Preset
        {
            public string Name { get; set; }
            public int Width { get; set; }
            public int Height { get; set; }
        }

        static void LoadSystemCursor()
        {
            try {
                string arrowPath = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Cursors", "Arrow", null) as string;
                if (!string.IsNullOrEmpty(arrowPath)) {
                    arrowPath = Environment.ExpandEnvironmentVariables(arrowPath);
                    IntPtr hCursor = LoadCursorFromFile(arrowPath);
                    if (hCursor != IntPtr.Zero) myCustomDefault = new Cursor(hCursor);
                }
                string handPath = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Cursors", "Hand", null) as string;
                if (!string.IsNullOrEmpty(handPath)) {
                    handPath = Environment.ExpandEnvironmentVariables(handPath);
                    IntPtr hCursor = LoadCursorFromFile(handPath);
                    if (hCursor != IntPtr.Zero) myCustomHand = new Cursor(hCursor);
                }
            } catch { }
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            LoadSystemCursor();

            if (File.Exists(configFile))
            {
                string[] lines = File.ReadAllLines(configFile);
                if (lines.Length >= 1)
                {
                    isEnglish = lines[0] == "1";
                }
                if (lines.Length >= 2)
                {
                    int mode;
                    if (int.TryParse(lines[1].Trim(), out mode)) appMode = mode;
                }
                if (lines.Length >= 3)
                {
                    int last;
                    if (int.TryParse(lines[2].Trim(), out last)) lastServer = last;
                }
            }
            else
            {
                if (!ShowFirstRunLanguage()) return;
                appMode = 0;
                lastServer = -1;
                SaveConfig();
            }

            if (appMode == 1)
            {
                // 记住上次选择；从未选过时按语言默认：英文 → 国际服，中文 → 国服
                if (lastServer == 0 || lastServer == 1) isIntlServer = (lastServer == 1);
                else isIntlServer = isEnglish;
            }
            else
            {
                if (!ShowServerSelectionForStartup()) return;
            }

            ApplyServerPaths();


            string startMsg = isEnglish ? 
                "Welcome to " + appTitle + " " + currentVersion + "!\n\n" +
                "Bilibili: https://space.bilibili.com/1392176543\n" +
                "Made with DeepSeek\n\n" +
                "Open Bilibili page?" :
                "欢迎使用 " + appTitle + " " + currentVersion + "！\n\n" +
                "作者主页：https://space.bilibili.com/1392176543\n" +
                "用 DeepSeek 做的，尽力了\n\n" +
                "是否打开作者的主页？";

            if (MessageBox.Show(startMsg, isEnglish ? "About" : "关于软件", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                Process.Start("https://space.bilibili.com/1392176543");
            }

            form = new Form();
            form.Size = new Size(400, 380);
            form.StartPosition = FormStartPosition.CenterScreen;
            form.FormBorderStyle = FormBorderStyle.None;
            form.BackColor = Color.White;
            form.Cursor = myCustomDefault;
            form.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, form.Width, form.Height, 10, 10));

            form.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(form.Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero); }
            };

            try { form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label lblClose = new Label();
            lblClose.Text = "✕";
            lblClose.Font = new Font("Microsoft YaHei", 12F, FontStyle.Bold);
            lblClose.ForeColor = Color.Gray;
            lblClose.Location = new Point(365, 10);
            lblClose.AutoSize = true;
            lblClose.Cursor = myCustomHand;
            lblClose.MouseEnter += (s, e) => { lblClose.ForeColor = Color.Red; };
            lblClose.MouseLeave += (s, e) => { lblClose.ForeColor = Color.Gray; };
            lblClose.Click += (s, e) => { Application.Exit(); };
            form.Controls.Add(lblClose);

            lblLangSwitch = new Label();
            lblLangSwitch.Font = new Font("Microsoft YaHei", 10F, FontStyle.Bold);
            lblLangSwitch.ForeColor = Color.Gray;
            lblLangSwitch.Location = new Point(330, 10);
            lblLangSwitch.AutoSize = true;
            lblLangSwitch.Cursor = myCustomHand;
            lblLangSwitch.MouseEnter += (s, e) => { lblLangSwitch.ForeColor = Color.Blue; };
            lblLangSwitch.MouseLeave += (s, e) => { lblLangSwitch.ForeColor = Color.Gray; };
            lblLangSwitch.Click += (s, e) => { 
                bool nextLang = !isEnglish;
                isEnglish = nextLang;
                SaveConfig();
                
                string restartMsg = nextLang ? 
                    "Language switched to English.\nPlease restart the application to apply." : 
                    "语言已切换为中文。\n请重新打开软件以生效。";
                
                MessageBox.Show(restartMsg, nextLang ? "Restart Required" : "需要重启", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Application.Exit();
            };
            form.Controls.Add(lblLangSwitch);

            lblServerSwitch = new Label();
            lblServerSwitch.Font = new Font("微软雅黑", 9F, FontStyle.Bold);
            lblServerSwitch.ForeColor = Color.Gray;
            lblServerSwitch.Location = new Point(30, 12);
            lblServerSwitch.AutoSize = true;
            lblServerSwitch.Cursor = myCustomHand;
            lblServerSwitch.MouseEnter += (s, e) => { lblServerSwitch.ForeColor = Color.Blue; };
            lblServerSwitch.MouseLeave += (s, e) => { lblServerSwitch.ForeColor = Color.Gray; };
            lblServerSwitch.Click += (s, e) => { ToggleServer(); };
            form.Controls.Add(lblServerSwitch);

            lblTitle = new Label();
            lblTitle.Font = new Font("微软雅黑", 12F, FontStyle.Bold);
            lblTitle.Location = new Point(30, 40);
            lblTitle.Size = new Size(300, 30);
            form.Controls.Add(lblTitle);

            btn1 = CreateStyledButton("", 85);
            btn1.Click += (s, e) => ShowPresetWindow();
            form.Controls.Add(btn1);

            btn2 = CreateStyledButton("", 135);
            btn2.Click += new EventHandler(Btn2_Click);
            form.Controls.Add(btn2);

            btn3 = CreateStyledButton("", 185);
            btn3.Click += new EventHandler(Btn3_Click);
            form.Controls.Add(btn3);

            lblStatus = new Label();
            lblStatus.Location = new Point(20, 245);
            lblStatus.Size = new Size(300, 20);
            lblStatus.ForeColor = Color.DimGray;
            lblStatus.Font = new Font("微软雅黑", 9F, FontStyle.Regular);
            form.Controls.Add(lblStatus);

            ApplyLanguage(); 
            UpdateCurrentResolution();

            form.Shown += (s, e) => {
                Task.Run(() => { System.Threading.Thread.Sleep(1500); CheckForUpdates(); });
            };

            Application.Run(form);
        }

        // config.ini: 第1行语言（0中文/1英文），第2行AppMode，第3行上次选择的服务器（-1未选/0国服/1国际服）
        static void SaveConfig()
        {
            try
            {
                string[] lines = new string[] {
                    isEnglish ? "1" : "0",
                    appMode.ToString(),
                    lastServer.ToString()
                };
                File.WriteAllLines(configFile, lines);
            }
            catch { }
        }

        static bool ShowFirstRunLanguage()
        {
            Form f = new Form();
            f.Size = new Size(360, 240);
            f.FormBorderStyle = FormBorderStyle.None;
            f.BackColor = Color.White;
            f.Cursor = myCustomDefault;
            f.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, f.Width, f.Height, 10, 10));
            f.StartPosition = FormStartPosition.CenterScreen;
            f.TopMost = true;

            f.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(f.Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero); }
            };

            Label lblClose = new Label();
            lblClose.Text = "✕";
            lblClose.Font = new Font("Microsoft YaHei", 12F, FontStyle.Bold);
            lblClose.ForeColor = Color.Gray;
            lblClose.Location = new Point(325, 10);
            lblClose.AutoSize = true;
            lblClose.Cursor = myCustomHand;
            lblClose.MouseEnter += (s, e) => { lblClose.ForeColor = Color.Red; };
            lblClose.MouseLeave += (s, e) => { lblClose.ForeColor = Color.Gray; };
            lblClose.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };
            f.Controls.Add(lblClose);

            Label title = new Label();
            title.Text = "Please select language / 请选择语言";
            title.Font = new Font("微软雅黑", 12F, FontStyle.Bold);
            title.Location = new Point(30, 25);
            title.AutoSize = true;
            f.Controls.Add(title);

            Button btnCN = new Button();
            btnCN.Text = "Chinese (中文)";
            btnCN.Size = new Size(280, 40);
            btnCN.Location = new Point(40, 80);
            btnCN.FlatStyle = FlatStyle.Flat;
            btnCN.FlatAppearance.BorderColor = Color.LightGray;
            btnCN.BackColor = Color.White;
            btnCN.Cursor = myCustomHand;
            btnCN.Click += (s, e) => { isEnglish = false; f.DialogResult = DialogResult.OK; f.Close(); };
            f.Controls.Add(btnCN);

            Button btnEN = new Button();
            btnEN.Text = "English";
            btnEN.Size = new Size(280, 40);
            btnEN.Location = new Point(40, 140);
            btnEN.FlatStyle = FlatStyle.Flat;
            btnEN.FlatAppearance.BorderColor = Color.LightGray;
            btnEN.BackColor = Color.White;
            btnEN.Cursor = myCustomHand;
            btnEN.Click += (s, e) => { isEnglish = true; f.DialogResult = DialogResult.OK; f.Close(); };
            f.Controls.Add(btnEN);

            return f.ShowDialog() == DialogResult.OK;
        }

        static bool ShowServerSelectionForStartup()
        {
            Form f = new Form();
            f.Size = new Size(360, 260);
            f.FormBorderStyle = FormBorderStyle.None;
            f.BackColor = Color.White;
            f.Cursor = myCustomDefault;
            f.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, f.Width, f.Height, 10, 10));
            f.StartPosition = FormStartPosition.CenterScreen;
            f.TopMost = true;

            f.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(f.Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero); }
            };

            Label lblClose = new Label();
            lblClose.Text = "✕";
            lblClose.Font = new Font("Microsoft YaHei", 12F, FontStyle.Bold);
            lblClose.ForeColor = Color.Gray;
            lblClose.Location = new Point(325, 10);
            lblClose.AutoSize = true;
            lblClose.Cursor = myCustomHand;
            lblClose.MouseEnter += (s, e) => { lblClose.ForeColor = Color.Red; };
            lblClose.MouseLeave += (s, e) => { lblClose.ForeColor = Color.Gray; };
            lblClose.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };
            f.Controls.Add(lblClose);

            Label title = new Label();
            title.Text = isEnglish ? "Select Server Version" : "请选择服务器版本";
            title.Font = new Font("微软雅黑", 12F, FontStyle.Bold);
            title.Location = new Point(30, 25);
            title.AutoSize = true;
            f.Controls.Add(title);

            if (isEnglish)
            {
                Button btnIntl = new Button();
                btnIntl.Text = "Super Sus (International)";
                btnIntl.Size = new Size(280, 40);
                btnIntl.Location = new Point(40, 80);
                btnIntl.FlatStyle = FlatStyle.Flat;
                btnIntl.FlatAppearance.BorderColor = Color.LightGray;
                btnIntl.BackColor = Color.White;
                btnIntl.Cursor = myCustomHand;
                btnIntl.Click += (s, e) => { isIntlServer = true; f.DialogResult = DialogResult.OK; f.Close(); };
                f.Controls.Add(btnIntl);
            }
            else
            {
                Button btnCN = new Button();
                btnCN.Text = "国服 (太空杀)";
                btnCN.Size = new Size(280, 40);
                btnCN.Location = new Point(40, 80);
                btnCN.FlatStyle = FlatStyle.Flat;
                btnCN.FlatAppearance.BorderColor = Color.LightGray;
                btnCN.BackColor = Color.White;
                btnCN.Cursor = myCustomHand;
                btnCN.Click += (s, e) => { isIntlServer = false; f.DialogResult = DialogResult.OK; f.Close(); };
                f.Controls.Add(btnCN);

                Button btnIntl = new Button();
                btnIntl.Text = "国际服 (Super Sus)";
                btnIntl.Size = new Size(280, 40);
                btnIntl.Location = new Point(40, 140);
                btnIntl.FlatStyle = FlatStyle.Flat;
                btnIntl.FlatAppearance.BorderColor = Color.LightGray;
                btnIntl.BackColor = Color.White;
                btnIntl.Cursor = myCustomHand;
                btnIntl.Click += (s, e) => { isIntlServer = true; f.DialogResult = DialogResult.OK; f.Close(); };
                f.Controls.Add(btnIntl);
            }

            return f.ShowDialog() == DialogResult.OK;
        }

        static void ApplyLanguage()
        {
            form.Text = appTitle + " v" + currentVersion;
            lblTitle.Text = isEnglish ? "Select an operation:" : "请选择要执行的操作：";
            btn1.Text = isEnglish ? "1. My Resolution Presets" : "1. 我的分辨率预设";
            btn2.Text = isEnglish ? "2. Switch to Ultrawide" : "2. 一键切换超宽分辨率";
            btn3.Text = isEnglish ? "3. Custom Resolution" : "3. 自定义宽高修改";
            lblLangSwitch.Text = isEnglish ? "中" : "EN";

            if (lblServerSwitch != null)
            {
                string serverName = isIntlServer
                    ? (isEnglish ? "International" : "国际服")
                    : (isEnglish ? "CN" : "国服");
                lblServerSwitch.Text = (isEnglish ? "Server: " : "服务器: ") + serverName + "  ⇄";
            }

            UpdateCurrentResolution();
        }

        // Scan all subkeys under HKCU\SOFTWARE\je for CN-related games.
        // Super Sus is explicitly excluded; every other existing game key is updated.
        static List<string> DetectCnRegistryPaths()
        {
            List<string> paths = new List<string>();
            try
            {
                using (RegistryKey je = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\je"))
                {
                    if (je != null)
                    {
                        string[] names = je.GetSubKeyNames();
                        foreach (string name in names)
                        {
                            if (string.Equals(name, "Super Sus", StringComparison.OrdinalIgnoreCase)) continue;
                            using (RegistryKey child = je.OpenSubKey(name))
                            {
                                if (child != null) paths.Add(@"SOFTWARE\je\" + name);
                            }
                        }
                    }
                }
            }
            catch { }

            // Preserve compatibility when no child key is discoverable yet.
            if (paths.Count == 0) paths.Add(regPathCN);
            return paths;
        }

        static void ApplyServerPaths()
        {
            if (isIntlServer)
            {
                currentRegPath = regPathIntl;
                currentBackupFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "1_sus.reg");
                currentPresetFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "presets_sus.txt");
                appTitle = "Super Sus - Resolution Tool";
                appPrefix = "SuperSus";
            }
            else
            {
                currentCnRegPaths = DetectCnRegistryPaths();
                currentRegPath = currentCnRegPaths[0];
                currentBackupFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "1_guofu.reg");
                currentPresetFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "presets_guofu.txt");
                appTitle = "太空杀 - 国服分辨率工具";
                appPrefix = "太空杀";
            }
        }

        // 主界面“切换服务器”：国服 ⇄ 国际服，无需重启，并记住选择
        static void ToggleServer()
        {
            isIntlServer = !isIntlServer;
            lastServer = isIntlServer ? 1 : 0;
            SaveConfig();
            ApplyServerPaths();
            ApplyLanguage();
        }

        static void UpdateCurrentResolution()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(currentRegPath))
                {
                    if (key != null)
                    {
                        object w = key.GetValue("Screenmanager Resolution Width_h182942802");
                        object h = key.GetValue("Screenmanager Resolution Height_h2627697771");
                        if (w != null && h != null) { 
                            lblStatus.Text = (isEnglish ? "Current: " : "当前分辨率: ") + w.ToString() + " x " + h.ToString(); 
                            return; 
                        }
                    }
                    lblStatus.Text = isEnglish ? "Current: Not Found" : "当前分辨率: 未找到";
                }
            }
            catch { lblStatus.Text = isEnglish ? "Current: Read Failed" : "当前分辨率: 读取失败"; }
        }

        static void ShowPresetWindow()
        {
            presetWindow = new Form();
            presetWindow.Text = isEnglish ? "My Presets (" + appPrefix + ")" : "我的预设 (" + appPrefix + ")";
            presetWindow.Size = new Size(400, 520);
            presetWindow.FormBorderStyle = FormBorderStyle.None;
            presetWindow.BackColor = Color.White;
            presetWindow.Cursor = myCustomDefault;
            presetWindow.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, presetWindow.Width, presetWindow.Height, 10, 10));
            presetWindow.StartPosition = FormStartPosition.CenterParent;
            
            presetWindow.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(presetWindow.Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero); }
            };

            Label lblClose = new Label();
            lblClose.Text = "✕";
            lblClose.Font = new Font("Microsoft YaHei", 10F, FontStyle.Bold);
            lblClose.ForeColor = Color.Gray;
            lblClose.Location = new Point(365, 10);
            lblClose.AutoSize = true;
            lblClose.Cursor = myCustomHand;
            lblClose.MouseEnter += (s, e) => { lblClose.ForeColor = Color.Red; };
            lblClose.MouseLeave += (s, e) => { lblClose.ForeColor = Color.Gray; };
            lblClose.Click += (s, e) => { presetWindow.Close(); };
            presetWindow.Controls.Add(lblClose);

            Label title = new Label();
            title.Text = isEnglish ? "Saved Presets (" + appPrefix + "):" : "已保存的分辨率预设 (" + appPrefix + ")：";
            title.Font = new Font("微软雅黑", 11F, FontStyle.Bold);
            title.Location = new Point(20, 25);
            title.AutoSize = true;
            presetWindow.Controls.Add(title);

            presetPanel = new FlowLayoutPanel();
            presetPanel.Location = new Point(20, 60);
            presetPanel.Size = new Size(360, 340);
            presetPanel.AutoScroll = true;
            presetPanel.FlowDirection = FlowDirection.TopDown;
            presetPanel.WrapContents = false;
            presetWindow.Controls.Add(presetPanel);

            RefreshPresetList(isEnglish);

            Button btnSaveNew = new Button();
            btnSaveNew.Text = isEnglish ? "＋ Add New Preset" : "＋ 添加新的预设";
            btnSaveNew.Size = new Size(360, 35);
            btnSaveNew.Location = new Point(20, 420);
            btnSaveNew.FlatStyle = FlatStyle.Flat;
            btnSaveNew.FlatAppearance.BorderColor = Color.LightGray;
            btnSaveNew.BackColor = Color.White;
            btnSaveNew.Cursor = myCustomHand;
            btnSaveNew.Click += (s, e) => {
                string[] result = ShowEditPresetDialog("", 1914, 536, false, isEnglish);
                if (result != null) {
                    try {
                        List<Preset> list = LoadPresets();
                        list.Add(new Preset { Name = result[0], Width = int.Parse(result[1]), Height = int.Parse(result[2]) });
                        SavePresets(list);
                        RefreshPresetList(isEnglish);
                    } catch { }
                }
            };
            presetWindow.Controls.Add(btnSaveNew);

            presetWindow.ShowDialog();
        }

        static void RefreshPresetList(bool english)
        {
            presetPanel.Controls.Clear();
            List<Preset> presets = LoadPresets();
            
            if (presets.Count == 0)
            {
                Label empty = new Label();
                empty.Text = english ? "No presets. Click below to add." : "暂无预设，可点击下方按钮添加。";
                empty.Font = new Font("微软雅黑", 10F);
                empty.ForeColor = Color.Gray;
                empty.AutoSize = true;
                presetPanel.Controls.Add(empty);
            }
            else
            {
                foreach (var p in presets)
                {
                    Panel item = new Panel();
                    item.Size = new Size(340, 60);
                    item.BackColor = Color.FromArgb(245, 245, 245);
                    item.Margin = new Padding(0, 0, 0, 10);
                    
                    Label lblName = new Label();
                    lblName.Text = p.Name + " (" + p.Width.ToString() + "x" + p.Height.ToString() + ")";
                    lblName.Font = new Font("微软雅黑", 10F, FontStyle.Bold);
                    lblName.Location = new Point(10, 18);
                    lblName.AutoSize = true;
                    item.Controls.Add(lblName);

                    Button btnApply = new Button();
                    btnApply.Text = english ? "Apply" : "应用";
                    btnApply.Size = new Size(55, 30);
                    btnApply.Location = new Point(180, 15);
                    btnApply.FlatStyle = FlatStyle.Flat;
                    btnApply.Cursor = myCustomHand;
                    string w = p.Width.ToString(); string h = p.Height.ToString();
                    btnApply.Click += (s, e) => { ApplyResolution(w, h); presetWindow.Close(); };
                    item.Controls.Add(btnApply);

                    Button btnRename = new Button();
                    btnRename.Text = english ? "Edit" : "修改"; 
                    btnRename.Size = new Size(55, 30);
                    btnRename.Location = new Point(240, 15);
                    btnRename.FlatStyle = FlatStyle.Flat;
                    btnRename.Cursor = myCustomHand;
                    btnRename.Click += (s, e) => {
                        string[] newData = ShowEditPresetDialog(p.Name, p.Width, p.Height, true, english);
                        if (newData != null) {
                            p.Name = newData[0];
                            p.Width = int.Parse(newData[1]);
                            p.Height = int.Parse(newData[2]);
                            SavePresets(presets);
                            RefreshPresetList(english);
                        }
                    };
                    item.Controls.Add(btnRename);

                    Button btnDel = new Button();
                    btnDel.Text = english ? "Del" : "删除";
                    btnDel.Size = new Size(45, 30);
                    btnDel.Location = new Point(300, 15);
                    btnDel.FlatStyle = FlatStyle.Flat;
                    btnDel.ForeColor = Color.Red;
                    btnDel.Cursor = myCustomHand;
                    btnDel.Click += (s, e) => {
                        string confirmMsg = english ? "Are you sure to delete?" : "确定删除该预设吗？";
                        if (MessageBox.Show(confirmMsg, english ? "Confirm" : "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) {
                            presets.Remove(p);
                            SavePresets(presets);
                            RefreshPresetList(english);
                        }
                    };
                    item.Controls.Add(btnDel);

                    presetPanel.Controls.Add(item);
                }
            }
        }

        static string[] ShowEditPresetDialog(string name, int w, int h, bool isEdit, bool english)
        {
            Form f = new Form();
            f.Text = isEdit ? (english ? "Edit Preset" : "修改预设") : (english ? "New Preset" : "新建预设");
            f.Size = new Size(320, 280);
            f.FormBorderStyle = FormBorderStyle.None;
            f.BackColor = Color.White;
            f.Cursor = myCustomDefault;
            f.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, f.Width, f.Height, 10, 10));
            f.StartPosition = FormStartPosition.CenterParent;

            f.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(f.Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero); }
            };
            f.KeyPreview = true;
            f.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); }
            };

            Label lblClose = new Label();
            lblClose.Text = "✕";
            lblClose.Font = new Font("Microsoft YaHei", 10F, FontStyle.Bold);
            lblClose.ForeColor = Color.Gray;
            lblClose.Location = new Point(288, 8);
            lblClose.AutoSize = true;
            lblClose.Cursor = myCustomHand;
            lblClose.MouseEnter += (s, e) => { lblClose.ForeColor = Color.Red; };
            lblClose.MouseLeave += (s, e) => { lblClose.ForeColor = Color.Gray; };
            lblClose.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };
            f.Controls.Add(lblClose);

            Label l1 = new Label() { Text = english ? "Name:" : "名称:", Left = 20, Top = 20, AutoSize = true, Font = new Font("微软雅黑", 10F) };
            TextBox t1 = new TextBox() { Left = 80, Top = 18, Width = 200, Text = name, Font = new Font("微软雅黑", 10F) };
            f.Controls.Add(l1); f.Controls.Add(t1);

            Label l2 = new Label() { Text = english ? "Width:" : "宽 (W):", Left = 20, Top = 65, AutoSize = true, Font = new Font("微软雅黑", 10F) };
            TextBox t2 = new TextBox() { Left = 80, Top = 63, Width = 200, Text = w.ToString(), Font = new Font("微软雅黑", 10F) };
            f.Controls.Add(l2); f.Controls.Add(t2);

            Label l3 = new Label() { Text = english ? "Height:" : "高 (H):", Left = 20, Top = 110, AutoSize = true, Font = new Font("微软雅黑", 10F) };
            TextBox t3 = new TextBox() { Left = 80, Top = 108, Width = 200, Text = h.ToString(), Font = new Font("微软雅黑", 10F) };
            f.Controls.Add(l3); f.Controls.Add(t3);

            Button btn = new Button() { Text = isEdit ? (english ? "Save" : "保存修改") : (english ? "Add" : "添加预设"), Left = 100, Top = 170, Width = 120, Height = 35, FlatStyle = FlatStyle.Flat, BackColor = Color.White, Cursor = myCustomHand };
            f.Controls.Add(btn);

            string[] result = null;
            btn.Click += (s, e) => {
                if (!string.IsNullOrEmpty(t1.Text) && !string.IsNullOrEmpty(t2.Text) && !string.IsNullOrEmpty(t3.Text)) {
                    result = new string[] { t1.Text, t2.Text, t3.Text };
                    f.Close();
                }
            };
            f.ShowDialog();
            return result;
        }

        static void Btn3_Click(object sender, EventArgs e)
        {
            string titleW = isEnglish ? "Custom Width" : "自定义宽度";
            string msgW = isEnglish ? "Enter Width (e.g., 1914):" : "请输入宽度 (如 1914):";
            string w = ShowCustomInput(titleW, msgW, "1914", isEnglish);
            if (string.IsNullOrEmpty(w)) return;

            string titleH = isEnglish ? "Custom Height" : "自定义高度";
            string msgH = isEnglish ? "Enter Height (e.g., 536):" : "请输入高度 (如 536):";
            string h = ShowCustomInput(titleH, msgH, "536", isEnglish);
            if (string.IsNullOrEmpty(h)) return;

            ApplyResolution(w, h);
        }

        static string ShowCustomInput(string title, string labelText, string defaultValue, bool english)
        {
            Form f = new Form();
            f.Text = title;
            f.Size = new Size(320, 180);
            f.FormBorderStyle = FormBorderStyle.None;
            f.BackColor = Color.White;
            f.Cursor = myCustomDefault;
            f.Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, f.Width, f.Height, 10, 10));
            f.StartPosition = FormStartPosition.CenterParent;

            Label lbl = new Label() { Text = labelText, Left = 20, Top = 30, AutoSize = true, Font = new Font("微软雅黑", 10F) };
            TextBox txt = new TextBox() { Left = 20, Top = 60, Width = 260, Text = defaultValue, Font = new Font("微软雅黑", 10F) };
            Button btn = new Button() { Text = english ? "OK" : "确定", Left = 110, Top = 110, Width = 80, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.White, Cursor = myCustomHand };
            f.Controls.Add(lbl); f.Controls.Add(txt); f.Controls.Add(btn);

            string result = null;
            btn.Click += (s, e) => { 
                if (!string.IsNullOrEmpty(txt.Text)) { result = txt.Text; f.Close(); }
            };
            f.ShowDialog();
            return result;
        }

        static List<Preset> LoadPresets()
        {
            List<Preset> list = new List<Preset>();
            if (!File.Exists(currentPresetFile)) return list;
            try
            {
                string[] lines = File.ReadAllLines(currentPresetFile);
                foreach (string line in lines)
                {
                    string[] parts = line.Split('|');
                    if (parts.Length == 3)
                    {
                        list.Add(new Preset { Name = parts[0], Width = int.Parse(parts[1]), Height = int.Parse(parts[2]) });
                    }
                }
            }
            catch { }
            return list;
        }

        static void SavePresets(List<Preset> list)
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (var p in list) { lines.Add(p.Name + "|" + p.Width + "|" + p.Height); }
                File.WriteAllLines(currentPresetFile, lines);
            }
            catch { }
        }

        static void ApplyResolution(string w, string h)
        {
            try
            {
                int iw = int.Parse(w); int ih = int.Parse(h);
                List<string> targetPaths = isIntlServer ? new List<string>(new string[] { currentRegPath }) : currentCnRegPaths;
                if (targetPaths == null || targetPaths.Count == 0) targetPaths = new List<string>(new string[] { currentRegPath });

                foreach (string targetPath in targetPaths)
                {
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(targetPath))
                    {
                        key.SetValue("Screenmanager Resolution Width_h182942802", iw, RegistryValueKind.DWord);
                        key.SetValue("Screenmanager Resolution Height_h2627697771", ih, RegistryValueKind.DWord);
                        key.SetValue("Screenmanager Resolution Window Width_h2524650974", iw, RegistryValueKind.DWord);
                        key.SetValue("Screenmanager Resolution Window Height_h1684712807", ih, RegistryValueKind.DWord);
                        key.SetValue("Screenmanager Resolution Width Default_h680557497", iw, RegistryValueKind.DWord);
                        key.SetValue("Screenmanager Resolution Height Default_h1380706816", ih, RegistryValueKind.DWord);
                        key.SetValue("ResolutionNew_h3187609911", 2, RegistryValueKind.DWord);
                    }
                }

                string successMsg = isEnglish ? "Applied: " + w + "x" + h + ". Check in game!" : "已应用: " + w + "x" + h + "，请进游戏查看！";
                MessageBox.Show(successMsg, isEnglish ? "Success" : "成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
                UpdateCurrentResolution();
            }
            catch (Exception ex)
            {
                string hint = "";
                if (ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
                {
                    hint = isEnglish
                        ? "\n\nHint: the registry key appears to be protected. Try running as administrator."
                        : "\n\n提示：该注册表项似乎受保护，可尝试以管理员身份运行。";
                }
                string failMsg = (isEnglish ? "Failed to apply." : "应用失败。")
                    + "\n\n" + ex.GetType().Name + ": " + ex.Message + hint;
                MessageBox.Show(failMsg, isEnglish ? "Error" : "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static Button CreateStyledButton(string text, int top) {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(30, top);
            btn.Size = new Size(320, 35);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.LightGray;
            btn.BackColor = Color.White;
            btn.Font = new Font("微软雅黑", 10F, FontStyle.Regular);
            btn.Cursor = myCustomHand;
            btn.MouseEnter += (s, e) => { btn.BackColor = Color.FromArgb(245, 245, 245); };
            btn.MouseLeave += (s, e) => { btn.BackColor = Color.White; };
            return btn;
        }

        static void CheckForUpdates()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                using (WebClient client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "Mozilla/5.0");
                    string url = versionUrl + "?t=" + DateTime.Now.Ticks;
                    string remoteVersionStr = client.DownloadString(url).Trim().Replace("\r", "").Replace("\n", "").Replace(" ", "").Replace("\t", "");
                    Version remoteVer;
                    Version currentVer;
                    if (Version.TryParse(remoteVersionStr, out remoteVer) && Version.TryParse(currentVersion, out currentVer))
                    {
                        if (remoteVer > currentVer)
                        {
                            form.Invoke(new Action(() => {
                                string updateMsg = isEnglish ? 
                                    "New version found!\nCurrent: " + currentVersion + "\nLatest: " + remoteVersionStr + "\n\nGo to GitHub to download?" : 
                                    "发现新版本！\n\n当前版本：" + currentVersion + "\n最新版本：" + remoteVersionStr + "\n\n是否前往 GitHub 下载最新版？";
                                DialogResult result = MessageBox.Show(updateMsg, isEnglish ? "Update" : "版本更新提醒", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                                if (result == DialogResult.Yes) Process.Start(updateUrl);
                            }));
                        }
                    }
                }
            }
            catch { }
        }

        static void Btn2_Click(object sender, EventArgs e)
        {
            ShowUltrawideChoice();
        }

        // Choose between the original resolution and the new 4096x500 mode.
        static void ShowUltrawideChoice()
        {
            Form f = new Form();
            f.Text = isEnglish ? "Ultrawide Resolution" : "超宽分辨率选择";
            f.Size = new Size(460, 300);
            f.StartPosition = FormStartPosition.CenterParent;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.BackColor = Color.White;

            Label title = new Label();
            title.Text = isEnglish ? "Choose a resolution:" : "请选择分辨率：";
            title.Font = new Font("微软雅黑", 11F, FontStyle.Bold);
            title.Location = new Point(25, 20);
            title.AutoSize = true;
            f.Controls.Add(title);

            Button original = new Button();
            original.Text = isEnglish ? "Original ultrawide\n1914 x 536" : "原本超宽分辨率\n1914 x 536";
            original.Location = new Point(25, 65);
            original.Size = new Size(185, 65);
            original.Cursor = myCustomHand;
            original.Click += (s, e) => {
                f.Close();
                ApplyResolution("1914", "536");
            };
            f.Controls.Add(original);

            Button newWide = new Button();
            newWide.Text = isEnglish ? "New ultrawide\n4096 x 500" : "新增超宽分辨率\n4096 x 500";
            newWide.Location = new Point(235, 65);
            newWide.Size = new Size(185, 65);
            newWide.Cursor = myCustomHand;
            newWide.Click += (s, e) => {
                f.Close();
                string warning = isEnglish
                    ? "4096 x 500 applied.\n\nRecording and uploading gameplay with this mode to video platforms may result in an account ban. Continue?"
                    : "将使用 4096 x 500。\n\n使用此模式录制并发布游戏视频到视频平台，可能存在封号风险。是否继续？";
                if (MessageBox.Show(warning, isEnglish ? "Risk warning" : "风险提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    ApplyResolution("4096", "500");
                }
            };
            f.Controls.Add(newWide);

            Label warningLabel = new Label();
            warningLabel.Text = isEnglish
                ? "Warning: custom ultrawide resolutions may affect compatibility."
                : "提示：自定义超宽分辨率可能影响兼容性。";
            warningLabel.ForeColor = Color.DarkOrange;
            warningLabel.Location = new Point(25, 155);
            warningLabel.Size = new Size(400, 35);
            f.Controls.Add(warningLabel);

            Button cancel = new Button();
            cancel.Text = isEnglish ? "Cancel" : "取消";
            cancel.Location = new Point(335, 210);
            cancel.Size = new Size(85, 32);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Cursor = myCustomHand;
            f.Controls.Add(cancel);
            f.CancelButton = cancel;

            f.ShowDialog();
        }


    }
}
