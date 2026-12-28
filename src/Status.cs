using System;
using System.IO;
using System.Text;

namespace MyUsage
{
    // Claude Code runs this as its status line. It only reads stdin and saves the two limits.
    static class StatusProgram
    {
        static int Main()
        {
            try
            {
                string input;
                using (StreamReader r = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8))
                    input = r.ReadToEnd();
                Console.WriteLine(Limits.FromStatusLine(input));
            }
            catch (Exception) { Console.WriteLine("MyUsage: could not read limits"); }
            return 0;
        }
    }
}
