using System;
using System.Windows.Forms;

namespace STTApp
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            try

            {
                ApplicationConfiguration.Initialize();
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"при выполнении программы возникла фатальная оказия: {ex}");
            }

            }
    }
}

