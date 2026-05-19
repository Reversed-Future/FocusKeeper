using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FocusKeeper
{
    public class WindowsHook : IDisposable
    {
        // 钩子类型
        public enum HookType
        {
            WH_GETMESSAGE = 3,
            WH_CALLWNDPROC = 4,
            WH_CALLWNDPROCRET = 12,
            WH_KEYBOARD_LL = 13,
            WH_MOUSE_LL = 14
        }

        // 钩子委托
        public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        // Windows API
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(HookType hookType, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        // 消息结构
        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        // 消息常量
        public const uint WM_ACTIVATE = 0x0006;
        public const uint WM_ACTIVATEAPP = 0x001C;
        public const uint WM_NCACTIVATE = 0x0086;
        public const uint WM_SETFOCUS = 0x0007;
        public const uint WM_KILLFOCUS = 0x0008;
        public const uint WA_INACTIVE = 0;
        public const uint WA_ACTIVE = 1;
        public const uint WA_CLICKACTIVE = 2;

        // 实例变量
        private IntPtr hookId = IntPtr.Zero;
        private HookProc hookProc;
        private HookType hookType;
        private IntPtr targetWindow = IntPtr.Zero;
        private bool isActive = false;

        public event EventHandler<FocusChangeEventArgs> OnFocusChangeAttempt;

        public class FocusChangeEventArgs : EventArgs
        {
            public IntPtr OldWindow { get; set; }
            public IntPtr NewWindow { get; set; }
            public bool Cancel { get; set; }
        }

        public WindowsHook(HookType type, IntPtr targetHwnd)
        {
            hookType = type;
            targetWindow = targetHwnd;
            hookProc = new HookProc(HookCallback);
        }

        public bool Install()
        {
            if (hookId != IntPtr.Zero) return false;

            using (var curProcess = System.Diagnostics.Process.GetCurrentProcess())
            using (var curModule = curProcess.MainModule)
            {
                hookId = SetWindowsHookEx(hookType, hookProc, 
                    GetModuleHandle(curModule.ModuleName), 0);
            }

            return hookId != IntPtr.Zero;
        }

        public void Uninstall()
        {
            if (hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hookId);
                hookId = IntPtr.Zero;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                if (hookType == HookType.WH_GETMESSAGE)
                {
                    MSG msg = (MSG)Marshal.PtrToStructure(lParam, typeof(MSG));
                    
                    // 检查是否是目标窗口的消息
                    if (msg.hwnd == targetWindow || targetWindow == IntPtr.Zero)
                    {
                        switch (msg.message)
                        {
                            case WM_ACTIVATE:
                                uint activeState = (uint)msg.wParam.ToInt32() & 0xFFFF;
                                if (activeState == WA_INACTIVE)
                                {
                                    // 触发事件
                                    var args = new FocusChangeEventArgs
                                    {
                                        OldWindow = msg.hwnd,
                                        NewWindow = (IntPtr)msg.lParam
                                    };
                                    OnFocusChangeAttempt?.Invoke(this, args);
                                    
                                    if (args.Cancel)
                                    {
                                        // 阻止失去焦点
                                        return (IntPtr)1;
                                    }
                                }
                                break;
                                
                            case WM_KILLFOCUS:
                                var killArgs = new FocusChangeEventArgs
                                {
                                    OldWindow = msg.hwnd,
                                    NewWindow = (IntPtr)msg.wParam
                                };
                                OnFocusChangeAttempt?.Invoke(this, killArgs);
                                
                                if (killArgs.Cancel)
                                {
                                    return (IntPtr)1;
                                }
                                break;
                        }
                    }
                }
            }

            return CallNextHookEx(hookId, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            Uninstall();
        }
    }
}