using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Otaku_Millionaire_Hot_Seat
{
    /// <summary>
    /// Tells whether the program was installed as an MSIX package. Such a copy lives in a folder
    /// that nobody can write to, so nothing can be put "next to the program" there.
    /// </summary>
    internal static class AppPackage
    {
        private const int NoPackage = 15700; // APPMODEL_ERROR_NO_PACKAGE

        private static readonly bool Installed = Detect();

        /// <summary>True when this copy of the program runs from an installed MSIX package.</summary>
        public static bool IsInstalledAsPackage
        {
            get { return Installed; }
        }

        private static bool Detect()
        {
            try
            {
                int length = 0;
                return GetCurrentPackageFullName(ref length, null) != NoPackage;
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                // A Windows that knows no packages.
                return false;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetCurrentPackageFullName(ref int length, StringBuilder fullName);
    }
}
