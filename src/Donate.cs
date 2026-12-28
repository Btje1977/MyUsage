using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace MyUsage
{
    static class Donate
    {
        // A section of the README, so the donation service can change without a new version of the app.
        const string Url = "https://github.com/Btje1977/MyUsage#donate";

        // Opens the donation page in the user's own browser. The app itself stays offline.
        public static void Open()
        {
            try { Process.Start(Url); }
            catch (Exception) { MessageBox.Show("Your browser could not be opened. The donation page is:\n" + Url, "MyUsage"); }
        }
    }
}
