//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

#if DISABLE_XAML_GENERATED_MAIN
using System;
using System.IO;
using Telegram.Native;
using Telegram.Services;
using Windows.Storage;

namespace Telegram
{
    public static class Program
    {
        private static string _logPath;

        private static void Log(string message)
        {
            try
            {
                if (_logPath == null)
                {
                    _logPath = Path.Combine(ApplicationData.Current.LocalFolder.Path, "boot_trace.txt");
                }
                File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss.fff}] {message}\n");
            }
            catch { }
        }

        static void Main(string[] args)
        {
            Log("Program.Main started");

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Log($"AppDomain.UnhandledException: {e.ExceptionObject}");
            };

            try
            {
                if (AnimationEffects.Supported)
                {
                    AnimationEffects.Initialize();

                    if (AnimationEffects.Enabled)
                    {
                        AnimationEffects.State = AppSettings.AreSmoothTransitionsEnabled
                            ? AnimationEffectsState.Enabled
                            : AnimationEffectsState.Disabled;
                    }
                }
                Log("AnimationEffects initialized");
            }
            catch (Exception ex)
            {
                Log($"AnimationEffects error (non-fatal): {ex}");
            }

            try
            {
                Log("Calling Application.Start");
                global::Windows.UI.Xaml.Application.Start((p) =>
                {
                    try
                    {
                        Log("Application.Start callback invoked, creating App()");
                        new App();
                        Log("App() instantiated successfully");
                    }
                    catch (Exception ex)
                    {
                        Log($"FATAL error during new App(): {ex}");
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                Log($"FATAL in Application.Start: {ex}");
                throw;
            }
        }
    }
}
#endif
