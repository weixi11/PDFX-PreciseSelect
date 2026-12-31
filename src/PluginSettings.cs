using System;
using System.IO;
using System.Text;
using System.Xml;

namespace PreciseSelect
{
    internal enum SelectionMode
    {
        Box,
        Point,
        Polygon
    }

    /// <summary>插件设置：选择方式与快捷键。缺失或损坏时回退到默认值，不阻止插件启动。</summary>
    internal sealed class PluginSettings
    {
        internal const string FileName = "settings.xml";
        internal const string RootName = "PreciseSelectSettings";

        internal HotkeyBinding Hotkey = HotkeyBinding.Default;
        internal SelectionMode Mode = SelectionMode.Point;
        internal bool PolygonInsideOnly = true;

        internal static PluginSettings Load(string path)
        {
            var result = new PluginSettings();
            try
            {
                if (String.IsNullOrEmpty(path) || !File.Exists(path))
                    return result;
                var document = new XmlDocument { XmlResolver = null };
                document.Load(path);
                var root = document.DocumentElement;
                if (root == null || root.Name != RootName)
                    return result;
                var node = root.SelectSingleNode("Hotkey");
                if (node != null)
                    result.Hotkey = HotkeyBinding.ParseOrDefault(node.InnerText);
                var mode = root.SelectSingleNode("SelectionMode");
                if (mode != null)
                    result.Mode = ParseMode(mode.InnerText);
                var polygonRule = root.SelectSingleNode("PolygonInsideOnly");
                bool insideOnly;
                if (polygonRule != null && Boolean.TryParse(polygonRule.InnerText.Trim(), out insideOnly))
                    result.PolygonInsideOnly = insideOnly;
            }
            catch (Exception)
            {
                result.Hotkey = HotkeyBinding.Default;
            }
            return result;
        }

        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            try
            {
                var document = new XmlDocument();
                document.AppendChild(document.CreateXmlDeclaration("1.0", "utf-8", null));
                var root = document.CreateElement(RootName);
                document.AppendChild(root);
                var node = document.CreateElement("Hotkey");
                node.InnerText = Hotkey.ToStorage();
                root.AppendChild(node);
                var mode = document.CreateElement("SelectionMode");
                mode.InnerText = Mode.ToString();
                root.AppendChild(mode);
                var polygonRule = document.CreateElement("PolygonInsideOnly");
                polygonRule.InnerText = PolygonInsideOnly ? "true" : "false";
                root.AppendChild(polygonRule);
                var writerSettings = new XmlWriterSettings {
                    Indent = true,
                    Encoding = new UTF8Encoding(false)
                };
                using (var writer = XmlWriter.Create(temporary, writerSettings))
                    document.Save(writer);
                File.Copy(temporary, path, true);
            }
            finally
            {
                try
                {
                    if (File.Exists(temporary))
                        File.Delete(temporary);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>只有明确列出的模式才覆盖默认值；缺失或非法值沿用默认的点选。</summary>
        internal static SelectionMode ParseMode(string text)
        {
            string value = (text ?? String.Empty).Trim();
            if (String.Equals(value, "Box", StringComparison.OrdinalIgnoreCase))
                return SelectionMode.Box;
            if (String.Equals(value, "Polygon", StringComparison.OrdinalIgnoreCase))
                return SelectionMode.Polygon;
            return SelectionMode.Point;
        }
    }
}
