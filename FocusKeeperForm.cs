using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FocusKeeper
{
    public partial class FocusKeeperForm : Form
    {
        // Windows API
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern IntPtr SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        // 常量
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int SW_RESTORE = 9;
        private const int SW_SHOW = 5;

        // 钩子相关
        private IntPtr hookId = IntPtr.Zero;
        private WindowsHook hook;
        private IntPtr targetWindow = IntPtr.Zero;
        private bool isProtecting = false;
        private bool forceTopMost = false;
        private System.Timers.Timer focusTimer;

        public FocusKeeperForm()
        {
            InitializeComponent();
            InitializeComponents();
        }

        private void InitializeComponents()
        {
            // 窗体设置
            this.Text = "窗口焦点保持工具";
            this.Size = new Size(450, 300);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;

            // 标题标签
            Label titleLabel = new Label
            {
                Text = "窗口焦点保持工具",
                Font = new Font("微软雅黑", 16, FontStyle.Bold),
                Location = new Point(20, 20),
                Size = new Size(300, 30)
            };

            // 当前活动窗口信息标签
            Label activeWindowLabel = new Label
            {
                Text = "当前活动窗口: 无",
                Location = new Point(20, 70),
                Size = new Size(400, 20)
            };

            // 选择窗口按钮
            Button selectButton = new Button
            {
                Text = "1. 选择窗口",
                Location = new Point(20, 100),
                Size = new Size(120, 40),
                BackColor = Color.LightBlue
            };

            // 开始保护按钮
            Button startButton = new Button
            {
                Text = "2. 开始保护",
                Location = new Point(150, 100),
                Size = new Size(120, 40),
                BackColor = Color.LightGreen,
                Enabled = false
            };

            // 停止保护按钮
            Button stopButton = new Button
            {
                Text = "3. 停止保护",
                Location = new Point(280, 100),
                Size = new Size(120, 40),
                BackColor = Color.LightCoral,
                Enabled = false
            };

            // 状态标签
            Label statusLabel = new Label
            {
                Text = "状态: 未保护",
                Location = new Point(20, 160),
                Size = new Size(200, 20),
                ForeColor = Color.Gray
            };

            // 始终置顶复选框
            CheckBox topMostCheckBox = new CheckBox
            {
                Text = "强制窗口始终置顶",
                Location = new Point(20, 190),
                Size = new Size(200, 20)
            };

            // 热键标签
            Label hotkeyLabel = new Label
            {
                Text = "热键: F6 - 切换保护状态  |  F7 - 切换置顶状态",
                Location = new Point(20, 220),
                Size = new Size(400, 20),
                Font = new Font("宋体", 9)
            };

            // 窗口信息文本框
            TextBox infoTextBox = new TextBox
            {
                Location = new Point(20, 150),
                Size = new Size(400, 100),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical
            };
            infoTextBox.Visible = false;

            // 添加到窗体
            this.Controls.AddRange(new Control[] {
                titleLabel, activeWindowLabel, selectButton, startButton, 
                stopButton, statusLabel, topMostCheckBox, hotkeyLabel, infoTextBox
            });

            // 按钮事件
            selectButton.Click += (s, e) => SelectWindow(activeWindowLabel, startButton);
            startButton.Click += (s, e) => StartProtection(startButton, stopButton, statusLabel);
            stopButton.Click += (s, e) => StopProtection(startButton, stopButton, statusLabel);
            topMostCheckBox.CheckedChanged += (s, e) => forceTopMost = topMostCheckBox.Checked;

            // 设置热键
            this.KeyPreview = true;
            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F6)
                {
                    if (isProtecting) StopProtection(startButton, stopButton, statusLabel);
                    else StartProtection(startButton, stopButton, statusLabel);
                }
                else if (e.KeyCode == Keys.F7)
                {
                    topMostCheckBox.Checked = !topMostCheckBox.Checked;
                }
            };

            // 初始化定时器
            focusTimer = new System.Timers.Timer(100); // 100ms检查一次
            focusTimer.Elapsed += (s, e) => CheckAndRestoreFocus();
            focusTimer.AutoReset = true;
        }

        private void SelectWindow(Label activeWindowLabel, Button startButton)
        {
            // 启动窗口选择模式
            var selector = new WindowSelectorForm();
            if (selector.ShowDialog() == DialogResult.OK && selector.SelectedWindow != IntPtr.Zero)
            {
                targetWindow = selector.SelectedWindow;
                string windowTitle = GetWindowTitle(targetWindow);
                activeWindowLabel.Text = $"已选择: {windowTitle}";
                activeWindowLabel.ForeColor = Color.Green;
                startButton.Enabled = true;
            }
        }

        private Label toastLabel;
        private System.Threading.Timer toastTimer;
        private bool isShowingToast = false;
        
        private void ShowMainFormToast(string message, int durationMs = 2000)
        {
            try
            {
                // 标记正在显示 toast，暂停焦点检查
                isShowingToast = true;
                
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
                
                // 创建新的 toast 标签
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
                
                // 添加圆角效果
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
                
                // 设置定时器自动消失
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
                            isShowingToast = false;
                            
                            // toast 消失后，立即恢复一次焦点
                            if (isProtecting && targetWindow != IntPtr.Zero)
                            {
                                RestoreFocus();
                            }
                        });
                    }
                    catch 
                    { 
                        isShowingToast = false; 
                    }
                }, null, durationMs, System.Threading.Timeout.Infinite);
            }
            catch { isShowingToast = false; }
        }
        
        private void StartProtection(Button startButton, Button stopButton, Label statusLabel)
        {
            if (targetWindow == IntPtr.Zero)
            {
                ShowMainFormToast("请先选择要保护的窗口！");
                return;
            }

            isProtecting = true;
            startButton.Enabled = false;
            stopButton.Enabled = true;
            statusLabel.Text = "状态: 保护中...";
            statusLabel.ForeColor = Color.Red;

            // 启动定时器
            focusTimer.Start();

            // 显示 Toast 提示
            ShowMainFormToast($"已开始保护: {GetWindowTitle(targetWindow)}\n按F6切换保护状态");
        }

        private void StopProtection(Button startButton, Button stopButton, Label statusLabel)
        {
            isProtecting = false;
            startButton.Enabled = true;
            stopButton.Enabled = false;
            statusLabel.Text = "状态: 未保护";
            statusLabel.ForeColor = Color.Gray;

            // 停止定时器
            focusTimer.Stop();
        }

        private void CheckAndRestoreFocus()
        {
            if (!isProtecting || targetWindow == IntPtr.Zero) return;

            this.Invoke((MethodInvoker)delegate
            {
                try
                {
                    IntPtr activeWindow = GetForegroundWindow();
                    
                    // 如果当前活动窗口不是我们的目标窗口
                    if (activeWindow != targetWindow && activeWindow != this.Handle)
                    {
                        RestoreFocus();
                    }

                    // 如果需要置顶
                    if (forceTopMost)
                    {
                        SetWindowPos(targetWindow, new IntPtr(-1), 0, 0, 0, 0, 
                            SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"检查焦点时出错: {ex.Message}");
                }
            });
        }

        private void RestoreFocus()
        {
            try
            {
                // 检查窗口是否仍然存在
                if (!IsWindowVisible(targetWindow)) return;

                // 如果窗口最小化了，先恢复
                if (IsIconic(targetWindow))
                {
                    ShowWindow(targetWindow, SW_RESTORE);
                }

                // 附加线程输入
                uint targetThreadId = GetWindowThreadProcessId(targetWindow, out uint targetProcessId);
                uint currentThreadId = GetCurrentThreadId();

                if (targetThreadId != currentThreadId)
                {
                    AttachThreadInput(currentThreadId, targetThreadId, true);
                }

                // 设置前景窗口
                SetForegroundWindow(targetWindow);

                if (targetThreadId != currentThreadId)
                {
                    AttachThreadInput(currentThreadId, targetThreadId, false);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"恢复焦点失败: {ex.Message}");
            }
        }

        private string GetWindowTitle(IntPtr hWnd)
        {
            const int nChars = 256;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(nChars);
            if (GetWindowText(hWnd, sb, nChars) > 0)
            {
                return sb.ToString();
            }
            return "未知窗口";
        }

        private string GetWindowInfo(IntPtr hWnd)
        {
            string title = GetWindowTitle(hWnd);
            uint processId = 0;
            GetWindowThreadProcessId(hWnd, out processId);
            
            try
            {
                var process = Process.GetProcessById((int)processId);
                return $"窗口: {title}\n进程: {process.ProcessName} (PID: {processId})";
            }
            catch
            {
                return $"窗口: {title}\n进程ID: {processId}";
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (isProtecting)
            {
                var result = MessageBox.Show("焦点保护正在运行，确定要退出吗？", "确认", 
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
            
            focusTimer?.Stop();
            focusTimer?.Dispose();
            base.OnFormClosing(e);
        }
    }
}