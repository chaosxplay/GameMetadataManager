using System.Windows.Forms;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private static void ConfigureSplitterInitialRatio(SplitContainer splitter, double firstPanelRatio)
    {
        void ApplyDistance()
        {
            if (splitter.IsDisposed || !splitter.IsHandleCreated) return;
            var usable = splitter.ClientSize.Width - splitter.SplitterWidth;
            if (usable <= 0) return;
            var distance = Math.Clamp((int)Math.Round(usable * firstPanelRatio), 1, usable - 1);
            if (splitter.SplitterDistance != distance) splitter.SplitterDistance = distance;
        }
        splitter.HandleCreated += (_, _) => ApplyDistance();
    }

    private static void ConfigureSplitterRatio(SplitContainer splitter, double firstPanelRatio)
    {
        void ApplyDistance()
        {
            if (splitter.IsDisposed || !splitter.IsHandleCreated) return;
            var usable = splitter.ClientSize.Width - splitter.SplitterWidth;
            if (usable <= 0) return;
            var minimum = splitter.Panel1MinSize;
            var maximum = splitter.ClientSize.Width - splitter.SplitterWidth - splitter.Panel2MinSize;
            if (maximum < minimum) return;
            var distance = Math.Clamp((int)Math.Round(usable * firstPanelRatio), minimum, maximum);
            if (splitter.SplitterDistance != distance) splitter.SplitterDistance = distance;
        }
        splitter.HandleCreated += (_, _) => ApplyDistance();
        splitter.SizeChanged += (_, _) => ApplyDistance();
        splitter.ParentChanged += (_, _) => ApplyDistance();
    }

}
