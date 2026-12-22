using System;
using System.Linq;
using System.Windows.Forms;

namespace Otaku_Millionaire_Hot_Seat
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.SetCompatibleTextRenderingDefault(false);
            using (var context = new GameApplicationContext())
                Application.Run(context);
            GameAudio.Stop();
        }
    }

    // Exits once no visible host window remains (hidden Welcome and the uncloseable PlayerScreen/AskResult do not count).
    internal sealed class GameApplicationContext : ApplicationContext
    {
        private readonly Timer lifetime = new Timer { Interval = 100 };
        internal GameApplicationContext()
        {
            Forms.Welcome.Show();
            lifetime.Tick += (sender, args) =>
            {
                if (!Application.OpenForms.Cast<Form>().Any(f => f.Visible && f.ControlBox)) ExitThread();
            };
            lifetime.Start();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) lifetime.Dispose();
            base.Dispose(disposing);
        }
    }
}
