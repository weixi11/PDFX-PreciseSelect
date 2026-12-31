using System;
using System.IO;
using System.Windows.Forms;

namespace PreciseSelect
{
    internal static class HotkeySettingsTests
    {
        private static int checkedCases;

        private static void Expect(bool condition, string description)
        {
            if (!condition)
                throw new Exception("Failed: " + description);
            ++checkedCases;
        }

        private static void ExpectBinding(string text, Keys key, Keys modifiers, string description)
        {
            HotkeyBinding binding;
            Expect(HotkeyBinding.TryParse(text, out binding), description + " should parse");
            Expect(binding.Key == key && binding.Modifiers == modifiers, description + " value");
        }

        private static void ExpectRejected(string text, string description)
        {
            HotkeyBinding binding;
            Expect(!HotkeyBinding.TryParse(text, out binding), description + " should be rejected");
        }

        public static int Main()
        {
            string directory = null;
            try
            {
                Expect(HotkeyBinding.Default.ToDisplay() == "Ctrl+Alt+R", "default displays as Ctrl+Alt+R");
                Expect(HotkeyBinding.Default.ToStorage() == "Ctrl+Alt+R", "default storage is Ctrl+Alt+R");
                Expect(HotkeyBinding.Default.Key == Keys.R &&
                    HotkeyBinding.Default.Modifiers == (Keys.Control | Keys.Alt), "default key and modifiers");
                Expect(HotkeyBinding.Empty.IsEmpty && HotkeyBinding.Empty.ToDisplay() == String.Empty, "empty display");
                Expect(HotkeyBinding.Empty.ToStorage() == "None", "empty storage");

                HotkeyBinding roundTrip;
                Expect(HotkeyBinding.TryParse(HotkeyBinding.Default.ToStorage(), out roundTrip) &&
                    roundTrip.Equals(HotkeyBinding.Default), "default round-trips");
                ExpectBinding("alt+ctrl+r", Keys.R, Keys.Control | Keys.Alt, "lower case and reversed order");
                ExpectBinding(" Ctrl + Shift + F9 ", Keys.F9, Keys.Control | Keys.Shift, "padded combination");
                ExpectBinding("F9", Keys.F9, Keys.None, "bare function key");
                ExpectBinding("Ctrl+`", Keys.Oemtilde, Keys.Control, "punctuation key");
                ExpectBinding("Control+F2", Keys.F2, Keys.Control, "Control alias");
                ExpectBinding("None", Keys.None, Keys.None, "explicit none");
                ExpectBinding("R", Keys.R, Keys.None, "bare letter");
                ExpectBinding("Ctrl+Alt+Shift+R", Keys.R,
                    Keys.Control | Keys.Alt | Keys.Shift, "three modifiers");
                ExpectBinding("Shift+Ctrl+Alt+R", Keys.R,
                    Keys.Control | Keys.Alt | Keys.Shift, "canonical modifier order");

                ExpectRejected("", "blank text");
                ExpectRejected(null, "null text");
                ExpectRejected("Ctrl+Alt+NotAKey", "unknown key name");
                ExpectRejected("Ctrl+Alt+P+Q", "two main keys");
                ExpectRejected("Ctrl+Alt", "modifiers without a main key");
                ExpectRejected("1", "numeric mouse-button value");
                ExpectRejected("65", "numeric keyboard value");
                ExpectRejected("Ctrl+P,Alt", "comma flags cannot drop Alt");
                ExpectRejected("Ctrl+LButton", "mouse button is not a keyboard key");
                ExpectRejected("Ctrl+LWin+F9", "Windows modifier cannot be dropped");
                Expect(HotkeyBinding.ParseOrDefault("garbage").Equals(HotkeyBinding.Default),
                    "invalid storage falls back to default");
                Expect(HotkeyBinding.ParseOrDefault(null).Equals(HotkeyBinding.Default),
                    "null storage falls back to default");
                Expect(HotkeyBinding.ParseOrDefault("None").IsEmpty, "None stays empty");

                directory = Path.Combine(Path.GetTempPath(), "PreciseSelectHotkeyTests", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "settings.xml");

                PluginSettings missing = PluginSettings.Load(path);
                Expect(missing.Hotkey.Equals(HotkeyBinding.Default), "missing settings use default");
                Expect(missing.Mode == SelectionMode.Point, "missing settings default to point mode");
                Expect(missing.PolygonInsideOnly, "missing settings use strict polygon containment");
                Expect(PluginSettings.Load(null).Hotkey.Equals(HotkeyBinding.Default), "null path uses default");
                Expect(PluginSettings.Load(null).Mode == SelectionMode.Point, "null path defaults to point mode");
                Expect(PluginSettings.Load(null).PolygonInsideOnly, "null path keeps strict polygon rule");

                var saved = new PluginSettings {
                    Hotkey = new HotkeyBinding(Keys.F9, Keys.Control | Keys.Shift),
                    Mode = SelectionMode.Box
                };
                saved.Save(path);
                PluginSettings loaded = PluginSettings.Load(path);
                Expect(loaded.Hotkey.Equals(saved.Hotkey), "custom binding survives save/load");
                Expect(loaded.Hotkey.ToDisplay() == "Ctrl+Shift+F9", "custom binding display after load");
                Expect(loaded.Mode == SelectionMode.Box, "box mode survives save/load");
                Expect(loaded.PolygonInsideOnly, "polygon rule round-trips even while box mode is active");
                Expect(!File.Exists(path + ".tmp"), "temporary file is removed after save");

                var polygonSettings = new PluginSettings {
                    Mode = SelectionMode.Polygon, PolygonInsideOnly = false,
                    Hotkey = new HotkeyBinding(Keys.R, Keys.None)
                };
                polygonSettings.Save(path);
                loaded = PluginSettings.Load(path);
                Expect(loaded.Mode == SelectionMode.Polygon, "polygon mode survives save/load");
                Expect(!loaded.PolygonInsideOnly, "polygon touch rule survives save/load");
                Expect(loaded.Hotkey.Key == Keys.R && loaded.Hotkey.Modifiers == Keys.None,
                    "polygon settings preserve the shortcut");

                new PluginSettings { Hotkey = HotkeyBinding.Empty }.Save(path);
                loaded = PluginSettings.Load(path);
                Expect(loaded.Hotkey.IsEmpty, "cleared binding survives save/load");
                Expect(loaded.Mode == SelectionMode.Point, "fresh settings save point mode");
                Expect(loaded.PolygonInsideOnly, "fresh settings save inside rule");

                saved.Save(path);
                PluginSettings.Load(path);
                Expect(PluginSettings.Load(path).Hotkey.Equals(saved.Hotkey), "existing settings can be overwritten");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Box, "overwritten mode survives save/load");

                File.WriteAllText(path,
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
                    "<PreciseSelectSettings><Hotkey>R</Hotkey></PreciseSelectSettings>");
                Expect(PluginSettings.Load(path).Hotkey.Equals(new HotkeyBinding(Keys.R, Keys.None)),
                    "single-key storage is preserved");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Point,
                    "shortcut-only legacy settings adopt point mode");

                File.WriteAllText(path,
                    "<PreciseSelectSettings><Hotkey>R</Hotkey><SelectionMode>  bOx </SelectionMode></PreciseSelectSettings>");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Box,
                    "explicit box mode is parsed case-insensitively");
                Expect(PluginSettings.Load(path).Hotkey.Equals(new HotkeyBinding(Keys.R, Keys.None)),
                    "mode does not disturb the shortcut");

                File.WriteAllText(path,
                    "<PreciseSelectSettings><Hotkey>R</Hotkey><SelectionMode>Point</SelectionMode></PreciseSelectSettings>");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Point, "explicit point mode is parsed");

                File.WriteAllText(path,
                    "<PreciseSelectSettings><Hotkey>R</Hotkey><SelectionMode> polygon </SelectionMode>" +
                    "<PolygonInsideOnly>False</PolygonInsideOnly></PreciseSelectSettings>");
                loaded = PluginSettings.Load(path);
                Expect(loaded.Mode == SelectionMode.Polygon, "explicit polygon mode is parsed case-insensitively");
                Expect(!loaded.PolygonInsideOnly, "explicit polygon touch rule is parsed");
                Expect(loaded.Hotkey.Equals(new HotkeyBinding(Keys.R, Keys.None)),
                    "polygon rule does not disturb the shortcut");

                File.WriteAllText(path,
                    "<PreciseSelectSettings><SelectionMode>Polygon</SelectionMode>" +
                    "<PolygonInsideOnly>not-a-bool</PolygonInsideOnly></PreciseSelectSettings>");
                loaded = PluginSettings.Load(path);
                Expect(loaded.Mode == SelectionMode.Polygon && loaded.PolygonInsideOnly,
                    "invalid polygon rule falls back to strict containment");

                File.WriteAllText(path,
                    "<PreciseSelectSettings><Hotkey>R</Hotkey><SelectionMode>unknown</SelectionMode></PreciseSelectSettings>");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Point, "invalid mode falls back to point");
                Expect(PluginSettings.Load(path).Hotkey.Equals(new HotkeyBinding(Keys.R, Keys.None)),
                    "invalid mode keeps the shortcut");

                File.WriteAllText(path,
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
                    "<PreciseSelectSettings><Hotkey>Ctrl+Alt+NotAKey</Hotkey></PreciseSelectSettings>");
                Expect(PluginSettings.Load(path).Hotkey.Equals(HotkeyBinding.Default),
                    "invalid stored binding falls back to default");

                File.WriteAllText(path, "<PreciseSelectSettings><Hotkey>");
                Expect(PluginSettings.Load(path).Hotkey.Equals(HotkeyBinding.Default),
                    "truncated XML falls back to default");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Point,
                    "truncated XML falls back to point mode");

                File.WriteAllText(path, "<Other><Hotkey>F9</Hotkey></Other>");
                Expect(PluginSettings.Load(path).Hotkey.Equals(HotkeyBinding.Default),
                    "unrelated XML falls back to default");

                File.WriteAllText(path, "<PreciseSelectSettings><Other>true</Other></PreciseSelectSettings>");
                Expect(PluginSettings.Load(path).Hotkey.Equals(HotkeyBinding.Default),
                    "missing Hotkey element uses default");
                Expect(PluginSettings.Load(path).Mode == SelectionMode.Point,
                    "missing SelectionMode element uses point mode");
                Expect(PluginSettings.Load(path).PolygonInsideOnly,
                    "missing polygon rule uses strict containment");

                Console.WriteLine("HotkeySettings: " + checkedCases + " cases passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
            finally
            {
                try
                {
                    if (directory != null && Directory.Exists(directory))
                        Directory.Delete(directory, true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
