using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FocusKeeper
{
    public class WindowSelectorForm : Form
    {
        private ListView windowListView;
        private Button selectButton;
        private Button cancelButton;
        private TextBox searchTextBox;
        private List<WindowInfo> allWindows = new List<WindowInfo>();
        
        // 自动记录上次选择的窗口
        private static string settingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FocusKeeper", "lastwindow.txt");
        private static IntPtr lastSelectedWindow = IntPtr.Zero;
        
        public IntPtr SelectedWindow { get; private set; } = IntPtr.Zero;
        
        // Windows API
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);
        
        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);
        
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);
        
        private const int SW_RESTORE = 9;
        private const int SW_SHOW = 5;
        
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
        
        private class WindowInfo
        {
            public IntPtr Handle { get; set; }
            public string Title { get; set; }
            public string ProcessName { get; set; }
            public uint ProcessId { get; set; }
            public Rectangle Bounds { get; set; }
        }
        
        public WindowSelectorForm()
        {
            InitializeComponent();
            LoadWindows();
            LoadLastSelection();
        }
        
        private void LoadLastSelection()
        {
            try
            {
                // 加载上次选择的窗口
                if (File.Exists(settingsFile))
                {
                    string content = File.ReadAllText(settingsFile).Trim();
                    if (long.TryParse(content, out long handleValue))
                    {
                        lastSelectedWindow = new IntPtr(handleValue);
                    }
                }
                
                // 自动选中上次选择的窗口
                if (lastSelectedWindow != IntPtr.Zero)
                {
                    foreach (ListViewItem item in windowListView.Items)
                    {
                        var window = item.Tag as WindowInfo;
                        if (window != null && window.Handle == lastSelectedWindow)
                        {
                            item.Selected = true;
                            windowListView.EnsureVisible(item.Index);
                            break;
                        }
                    }
                }
            }
            catch { }
        }
        
        private void SaveLastSelection(IntPtr hwnd)
        {
            try
            {
                var dir = Path.GetDirectoryName(settingsFile);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(settingsFile, hwnd.ToInt64().ToString());
            }
            catch { }
        }
        
        private void InitializeComponent()
        {
            this.Text = "选择窗口";
            this.Size = new Size(600, 450);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            
            Label titleLabel = new Label
            {
                Text = "请选择一个窗口进行保护",
                Font = new Font("微软雅黑", 12, FontStyle.Bold),
                Location = new Point(20, 15),
                Size = new Size(300, 25)
            };
            
            Label hintLabel = new Label
            {
                Text = "提示: 双击列表项选择窗口，或先点击预览后选择",
                Location = new Point(20, 45),
                Size = new Size(400, 20),
                ForeColor = Color.Gray
            };
            
            searchTextBox = new TextBox
            {
                Location = new Point(20, 70),
                Size = new Size(540, 25),
                PlaceholderText = "搜索窗口..."
            };
            searchTextBox.TextChanged += (s, e) => FilterWindows();
            
            Label listLabel = new Label
            {
                Text = "窗口列表:",
                Location = new Point(20, 100),
                Size = new Size(100, 20)
            };
            
            windowListView = new ListView
            {
                Location = new Point(20, 120),
                Size = new Size(540, 230),
                FullRowSelect = true,
                GridLines = true,
                View = View.Details,
                MultiSelect = false
            };
            windowListView.Columns.Add("窗口标题", 300);
            windowListView.Columns.Add("进程", 120);
            windowListView.Columns.Add("位置", 100);
            windowListView.DoubleClick += (s, e) => ConfirmSelection();
            
            Panel buttonPanel = new Panel
            {
                Location = new Point(0, 360),
                Size = new Size(600, 50),
                Dock = DockStyle.Bottom
            };
            
            Button previewButton = new Button
            {
                Text = "预览窗口",
                Anchor = AnchorStyles.Left,
                Size = new Size(100, 30),
                BackColor = Color.LightYellow
            };
            previewButton.Click += PreviewSelectedWindow;
            
            selectButton = new Button
            {
                Text = "确定选择",
                Anchor = AnchorStyles.Left,
                Size = new Size(100, 30),
                BackColor = Color.LightGreen,
                DialogResult = DialogResult.OK
            };
            selectButton.Click += (s, e) => ConfirmSelection();
            
            cancelButton = new Button
            {
                Text = "取消",
                Anchor = AnchorStyles.Left,
                Size = new Size(100, 30),
                DialogResult = DialogResult.Cancel
            };
            
            // 取消按钮右侧与窗口列表右边缘(560)对齐
            cancelButton.Location = new Point(560 - 100, 10);
            
            // 确定选择按钮在取消按钮左边，间隔10px
            selectButton.Location = new Point(560 - 100 - 10 - 100, 10);
            
            // 预览窗口按钮在确定选择按钮左边，间隔10px
            previewButton.Location = new Point(560 - 100 - 10 - 100 - 10 - 100, 10);
            
            buttonPanel.Controls.AddRange(new Control[] { previewButton, selectButton, cancelButton });
            
            this.Controls.AddRange(new Control[] { 
                titleLabel, hintLabel, searchTextBox, 
                listLabel, windowListView, buttonPanel 
            });
            
            this.AcceptButton = selectButton;
            this.CancelButton = cancelButton;
        }
        
        private void LoadWindows()
        {
            allWindows.Clear();
            EnumWindows((hWnd, lParam) =>
            {
                if (ShouldIncludeWindow(hWnd))
                {
                    string title = GetWindowTitle(hWnd);
                    if (!string.IsNullOrWhiteSpace(title))
                    {
                        uint processId;
                        GetWindowThreadProcessId(hWnd, out processId);
                        string processName = GetProcessName(processId);
                        Rectangle bounds = GetWindowBounds(hWnd);
                        
                        allWindows.Add(new WindowInfo
                        {
                            Handle = hWnd,
                            Title = title,
                            ProcessName = processName,
                            ProcessId = processId,
                            Bounds = bounds
                        });
                    }
                }
                return true;
            }, IntPtr.Zero);
            
            // 按标题排序
            allWindows.Sort((a, b) => a.Title.CompareTo(b.Title));
            UpdateListView();
        }
        
        private bool ShouldIncludeWindow(IntPtr hWnd)
        {
            // 排除不可见窗口
            if (!IsWindowVisible(hWnd))
                return false;
            
            // 排除没有标题的窗口
            if (GetWindowTextLength(hWnd) == 0)
                return false;
            
            // 排除本程序窗口
            if (hWnd == this.Handle)
                return false;
            
            // 获取窗口样式，排除子窗口
            long style = GetWindowLong(hWnd, GWL_STYLE);
            long exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
            
            // 排除工具窗口和弹窗
            if ((exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_APPWINDOW) == 0)
                return false;
            
            // 排除最小化的窗口
            RECT rect;
            if (GetWindowRect(hWnd, out rect))
            {
                if (rect.Right - rect.Left <= 0 || rect.Bottom - rect.Top <= 0)
                    return false;
            }
            
            return true;
        }
        
        [DllImport("user32.dll")]
        private static extern long GetWindowLong(IntPtr hWnd, int nIndex);
        
        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;
        
        private string GetWindowTitle(IntPtr hWnd)
        {
            int length = GetWindowTextLength(hWnd);
            if (length == 0) return string.Empty;
            
            System.Text.StringBuilder sb = new System.Text.StringBuilder(length + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }
        
        private string GetProcessName(uint processId)
        {
            try
            {
                var process = System.Diagnostics.Process.GetProcessById((int)processId);
                return process.ProcessName;
            }
            catch
            {
                return $"PID: {processId}";
            }
        }
        
        private Rectangle GetWindowBounds(IntPtr hWnd)
        {
            RECT rect;
            if (GetWindowRect(hWnd, out rect))
            {
                return new Rectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
            }
            return Rectangle.Empty;
        }
        
        private void FilterWindows()
        {
            UpdateListView();
        }
        
        private void UpdateListView()
        {
            windowListView.Items.Clear();
            string filter = searchTextBox.Text.ToLower();
            
            foreach (var window in allWindows)
            {
                bool matchTitle = string.IsNullOrEmpty(filter) || 
                                   window.Title.ToLower().Contains(filter) ||
                                   window.ProcessName.ToLower().Contains(filter);
                
                if (matchTitle)
                {
                    var item = new ListViewItem(window.Title);
                    item.SubItems.Add(window.ProcessName);
                    item.SubItems.Add($"({window.Bounds.Left},{window.Bounds.Top})");
                    item.Tag = window;
                    windowListView.Items.Add(item);
                }
            }
        }
        
        private Label toastLabel;
        private System.Threading.Timer toastTimer;
        
        private void ShowToast(string message, int durationMs = 2000)
        {
            // 如果窗体正在关闭或已关闭，直接返回
            if (this.IsDisposed || !this.IsHandleCreated)
                return;
            
            try
            {
                // 移除旧的 toast
                if (toastLabel != null && !toastLabel.IsDisposed)
                {
                    this.Controls.Remove(toastLabel);
                    toastLabel.Dispose();
                    toastLabel = null;
                }
                if (toastTimer != null)
                {
                    toastTimer.Dispose();
                    toastTimer = null;
                }
                
                // 创建新的 toast 标签，显示在窗口正中央
                toastLabel = new Label
                {
                    Text = message,
                    TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = Color.FromArgb(230, 45, 45, 45),
                    ForeColor = Color.White,
                    Font = new Font("微软雅黑", 11),
                    AutoSize = false,
                    Size = new Size(380, 60),
                    FlatStyle = FlatStyle.Flat
                };
                toastLabel.AutoEllipsis = true;
                
                // 居中定位
                int centerX = (this.Width - toastLabel.Width) / 2;
                int centerY = (this.Height - toastLabel.Height) / 2;
                toastLabel.Location = new Point(centerX, centerY);
                
                // 添加圆角效果（使用 Region）
                System.Drawing.Drawing2D.GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath();
                int radius = 12;
                path.AddArc(0, 0, radius, radius, 180, 90);
                path.AddArc(toastLabel.Width - radius, 0, radius, radius, 270, 90);
                path.AddArc(toastLabel.Width - radius, toastLabel.Height - radius, radius, radius, 0, 90);
                path.AddArc(0, toastLabel.Height - radius, radius, radius, 90, 90);
                path.CloseFigure();
                toastLabel.Region = new Region(path);
                
                this.Controls.Add(toastLabel);
                toastLabel.BringToFront();
                
                // 设置定时器自动消失（直接移除，无淡出效果避免闪烁）
                toastTimer = new System.Threading.Timer(_ =>
                {
                    try
                    {
                        if (this.IsDisposed || !this.IsHandleCreated)
                            return;
                        
                        this.Invoke((MethodInvoker)delegate
                        {
                            if (toastLabel != null && !toastLabel.IsDisposed && this.Controls.Contains(toastLabel))
                            {
                                this.Controls.Remove(toastLabel);
                                toastLabel.Dispose();
                                toastLabel = null;
                            }
                        });
                    }
                    catch { }
                }, null, durationMs, System.Threading.Timeout.Infinite);
            }
            catch { }
        }
        
        private void PreviewSelectedWindow(object sender, EventArgs e)
        {
            if (windowListView.SelectedItems.Count > 0)
            {
                var window = windowListView.SelectedItems[0].Tag as WindowInfo;
                if (window != null)
                {
                    // 如果窗口最小化了，先恢复
                    if (IsIconic(window.Handle))
                    {
                        ShowWindow(window.Handle, SW_RESTORE);
                    }
                    
                    // 将窗口带到前台
                    SetForegroundWindow(window.Handle);
                    
                    // 显示 toast 提示
                    ShowToast($"已切换到: {window.Title}");
                }
            }
            else
            {
                ShowToast("请先在列表中选择一个窗口");
            }
        }
        
        private void ConfirmSelection()
        {
            if (windowListView.SelectedItems.Count > 0)
            {
                var window = windowListView.SelectedItems[0].Tag as WindowInfo;
                if (window != null)
                {
                    SelectedWindow = window.Handle;
                    SaveLastSelection(window.Handle);
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            else
            {
                ShowToast("请选择一个窗口");
            }
        }
    }
}
