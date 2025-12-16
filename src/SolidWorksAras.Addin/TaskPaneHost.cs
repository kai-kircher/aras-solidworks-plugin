using System;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using SolidWorks.Interop.sldworks;
using SolidWorksAras.Addin.TaskPane;
using SolidWorksAras.Core.Configuration;

namespace SolidWorksAras.Addin
{
    /// <summary>
    /// Windows Forms host control that embeds the WPF Task Pane in SolidWorks.
    /// </summary>
    public class TaskPaneHost : UserControl
    {
        private readonly ElementHost _elementHost;
        private readonly MainTaskPaneControl _taskPaneControl;

        /// <summary>
        /// Creates a new TaskPaneHost.
        /// </summary>
        /// <param name="swApp">The SolidWorks application instance.</param>
        /// <param name="settings">The plugin settings.</param>
        public TaskPaneHost(ISldWorks swApp, PluginSettings settings)
        {
            // Create the WPF control
            _taskPaneControl = new MainTaskPaneControl(swApp, settings);

            // Create the ElementHost to bridge WinForms and WPF
            _elementHost = new ElementHost
            {
                Dock = DockStyle.Fill,
                Child = _taskPaneControl
            };

            // Add the ElementHost to this UserControl
            Controls.Add(_elementHost);

            // Set up the control
            Dock = DockStyle.Fill;
            AutoScroll = true;
        }

        /// <summary>
        /// Called when a document is loaded in SolidWorks.
        /// </summary>
        public void OnDocumentLoaded(string docPathName)
        {
            _taskPaneControl.OnDocumentLoaded(docPathName);
        }

        /// <summary>
        /// Called when a document is closed in SolidWorks.
        /// </summary>
        public void OnDocumentClosed(string docPathName)
        {
            _taskPaneControl.OnDocumentClosed(docPathName);
        }

        /// <summary>
        /// Called when the active document changes in SolidWorks.
        /// </summary>
        public void OnActiveDocumentChanged()
        {
            _taskPaneControl.OnActiveDocumentChanged();
        }

        /// <summary>
        /// Disposes the control and its children.
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _elementHost?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
