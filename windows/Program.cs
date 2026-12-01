using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace PixelPets
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool selfTest = args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase));
            bool hourly = args.Any(a => string.Equals(a, "--hourly", StringComparison.OrdinalIgnoreCase));

            SpriteCatalog catalog;
            try
            {
                catalog = SpriteCatalog.LoadEmbedded();
            }
            catch (Exception ex)
            {
                if (selfTest)
                {
                    Console.Error.WriteLine("Cannot load sprites.json: " + ex);
                    return 1;
                }
                MessageBox.Show("无法加载 Pixel Pets 精灵数据：\n" + ex.Message, "Pixel Pets",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            if (selfTest)
            {
                return PetForm.RunSelfTest(catalog);
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\PixelPetsSingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    if (!hourly)
                    {
                        MessageBox.Show("Pixel Pets 已经在运行中，请在系统托盘查看图标。", "Pixel Pets",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return 0;
                }

                using (var form = new PetForm(catalog, hourly, selfTest: false))
                {
                    Application.Run(form);
                }

                mutex.ReleaseMutex();
                return 0;
            }
        }
    }
}
