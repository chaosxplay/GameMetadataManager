using System.Windows.Forms;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly Dictionary<Control, bool> _busyControlStates = new();

    private void SetBusy(bool busy, string? message = null)
    {
        UseWaitCursor = busy;
        var workspace = Controls.OfType<Panel>().FirstOrDefault();
        if (workspace is not null)
        {
            if (busy)
            {
                if (_busyControlStates.Count == 0)
                    CaptureControlEnabledStates(workspace);
                ApplyBusyControlState(workspace, true);
            }
            else
            {
                RestoreControlEnabledStates();
            }
        }
        _progressBar.Visible = busy;
        _progressBar.Style = busy ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
        if (message is not null) { _statusLabel.Text = message; Log(message); }
    }

    private void CaptureControlEnabledStates(Control control)
    {
        _busyControlStates[control] = control.Enabled;
        foreach (Control child in control.Controls)
            CaptureControlEnabledStates(child);
    }

    private void RestoreControlEnabledStates()
    {
        foreach (var state in _busyControlStates)
            if (!state.Key.IsDisposed)
                state.Key.Enabled = state.Value;
        _busyControlStates.Clear();
    }

    private bool ContainsCancellationButton(Control control) =>
        ReferenceEquals(control, _cancelScrapeButton) ||
        ReferenceEquals(control, _cancelTranslationButton) ||
        ReferenceEquals(control, _cancelMiximageButton) ||
        control.Controls.Cast<Control>().Any(ContainsCancellationButton);

    private void ApplyBusyControlState(Control control, bool busy)
    {
        if (ReferenceEquals(control, _cancelScrapeButton))
        {
            control.Enabled = busy && _selectedScrapeCancellation is not null;
            return;
        }
        if (ReferenceEquals(control, _cancelTranslationButton))
        {
            control.Enabled = busy && _translationCancellation is not null;
            return;
        }
        if (ReferenceEquals(control, _cancelMiximageButton))
        {
            control.Enabled = busy && _miximageGenerationCts is not null;
            return;
        }

        if (!control.Controls.Cast<Control>().Any(ContainsCancellationButton))
        {
            control.Enabled = !busy;
            return;
        }

        // Keep only the ancestor chains of active-operation cancel buttons enabled
        // so the user can stop the current operation while the rest of the UI is locked.
        control.Enabled = true;
        foreach (Control child in control.Controls)
            ApplyBusyControlState(child, busy);
    }
}
