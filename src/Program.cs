using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DshLauncher
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Cfg.Dpi = g.DpiX;
            }
            catch { Cfg.Dpi = 96f; }
            if (Cfg.Dpi <= 0) Cfg.Dpi = 96f;
            Application.Run(new MainForm());
        }
    }
}
