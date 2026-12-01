using System;
using System.IO;

namespace Lunaria
{
    internal static class PublicProfile
    {
        internal const string ProductId = "GPTDragonGirl";
        internal const string InstanceMutex = @"Local\GPTDragonGirl.Instance";
        internal const string ShowEvent = @"Local\GPTDragonGirl.Show";
        internal static string DirectoryPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductId); }
        }
    }
}
