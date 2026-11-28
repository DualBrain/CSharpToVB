using System;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text.Classification;
using Task = System.Threading.Tasks.Task;

namespace ColorDump
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [Guid("2f0b2f6e-6d3b-4b6e-8a53-6e4d3a1c9b10")]
    [ProvideAutoLoad(VSConstants.UICONTEXT.ShellInitialized_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class DumpPackage : AsyncPackage
    {
        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            VSColorTheme.ThemeChanged += _ => Dump();
            Dump();
        }

        private void Dump()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                var model = (IComponentModel)GetService(typeof(SComponentModel));
                var maps = model.GetService<IClassificationFormatMapService>();
                var registry = model.GetService<IClassificationTypeRegistryService>();
                var map = maps.GetClassificationFormatMap("text");
                var bg = VSColorTheme.GetThemedColor(EnvironmentColors.ToolWindowBackgroundColorKey);
                string theme = $"{bg.R}_{bg.G}_{bg.B}";
                var sb = new StringBuilder("name,r,g,b,bold,italic,explicit\n");
                var seen = new System.Collections.Generic.HashSet<string>();
                void Add(IClassificationType t)
                {
                    if (t == null || !seen.Add(t.Classification)) return;
                    var p = map.GetTextProperties(t);
                    var b = p.ForegroundBrush as SolidColorBrush;
                    sb.Append('"').Append(t.Classification).Append("\",");
                    if (b != null) sb.Append($"{b.Color.R},{b.Color.G},{b.Color.B},");
                    else sb.Append(",,,");
                    sb.Append($"{(p.Bold ? 1 : 0)},{(p.Italic ? 1 : 0)},{(p.ForegroundBrushEmpty ? 0 : 1)}\n");
                }
                foreach (var t in map.CurrentPriorityOrder) Add(t);
                // anything the registry knows by name that isn't in the priority order
                foreach (var n in new[] { "keyword", "keyword - control", "identifier", "class name", "struct name", "interface name", "enum name",
                    "delegate name", "module name", "type parameter name", "method name", "extension method name", "field name", "local name",
                    "parameter name", "property name", "event name", "namespace name", "label name", "constant name", "enum member name",
                    "static symbol", "string", "string - verbatim", "string - escape character", "comment", "xml doc comment - text",
                    "xml doc comment - delimiter", "xml doc comment - name", "xml doc comment - attribute name", "xml doc comment - attribute value",
                    "operator", "operator - overloaded", "punctuation", "number", "preprocessor keyword", "preprocessor text", "excluded code",
                    "plain text", "text", "unnecessary code", "regex - text", "regex - comment", "regex - character class", "regex - anchor",
                    "regex - quantifier", "regex - grouping", "regex - alternation", "regex - self escaped character", "regex - other escape",
                    "brace matching (rectangle)", "Brace Matching (Rectangle)", "Brace Matching (Highlight)",
                    "VB XML Attribute Name", "VB XML Attribute Quotes", "VB XML Attribute Value", "VB XML CData Section", "VB XML Comment",
                    "VB XML Delimiter", "VB XML Embedded Expression", "VB XML Entity Reference", "VB XML Name", "VB XML Processing Instruction", "VB XML Text" })
                    Add(registry.GetClassificationType(n));
                string dir = Environment.GetEnvironmentVariable("COLORDUMP_DIR") ?? Path.GetTempPath();
                File.WriteAllText(Path.Combine(dir, $"colors_{theme}.csv"), sb.ToString());
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "colordump_error.txt"), ex.ToString()); } catch { }
            }
        }
    }
}
