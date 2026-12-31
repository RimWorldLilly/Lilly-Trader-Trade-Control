using System;
using System.Globalization;
using System.IO;
using System.Text;
using Lilly;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.TraderTradeControl
{
    /// <summary>
    /// Stores user-triggered button actions and diagnostic reports separately
    /// from Player.log.
    /// </summary>
    internal static class TraderActionLog
    {
        private static readonly object Sync = new object();
        private static bool writeFailureReported;

        internal static string LogDirectory
        {
            get
            {
                return Path.Combine(
                    GenFilePaths.ConfigFolderPath,
                    "LillyTraderTradeControl");
            }
        }

        internal static string LogPath => Path.Combine(LogDirectory, "ButtonActions.log");

        internal static void OpenLogFolder()
        {
            RecordButton("로그 폴더 열기", LogDirectory);
            try
            {
                Directory.CreateDirectory(LogDirectory);
                Application.OpenURL(new Uri(LogDirectory).AbsoluteUri);
            }
            catch (Exception exception)
            {
                MyLog.Error("Failed to open Lilly Trader Trade Control log folder.");
                MyLog.Error(exception);
                Messages.Message(
                    "로그 폴더를 열 수 없습니다. 경로: " + LogDirectory,
                    MessageTypeDefOf.RejectInput,
                    false);
            }
        }

        internal static void RecordButton(string buttonName, string details = null)
        {
            Append("BUTTON", buttonName, details);
        }

        internal static void WriteReport(string actionName, string report)
        {
            Append("REPORT", actionName, report);
        }

        private static void Append(string recordType, string title, string details)
        {
            try
            {
                lock (Sync)
                {
                    string path = LogPath;
                    string directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory))
                        Directory.CreateDirectory(directory);

                    string timestamp = DateTime.Now.ToString(
                        "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
                    var builder = new StringBuilder();
                    builder.Append('[').Append(timestamp).Append("] ")
                        .Append(recordType).Append(": ")
                        .AppendLine(title ?? "(unknown)");

                    if (!string.IsNullOrEmpty(details))
                        builder.AppendLine(details.TrimEnd());

                    builder.AppendLine();
                    File.AppendAllText(path, builder.ToString(), new UTF8Encoding(false));
                }
            }
            catch (Exception exception)
            {
                if (writeFailureReported)
                    return;

                writeFailureReported = true;
                MyLog.Warning("Could not write button action log to '" + LogPath
                    + "'. " + exception.GetType().Name + ": " + exception.Message);
            }
        }
    }
}
