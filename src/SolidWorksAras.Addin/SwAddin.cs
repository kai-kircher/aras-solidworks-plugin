using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorks.Interop.swpublished;
using SolidWorksAras.Core.Configuration;

namespace SolidWorksAras.Addin
{
    /// <summary>
    /// SolidWorks Add-in for Aras Innovator integration.
    /// Provides a Task Pane interface for managing Parts, CAD Documents, and BOMs.
    /// </summary>
    [ComVisible(true)]
    [Guid("F9A5B3C2-4D6E-5F7A-8B9C-0D1E2F3A4B5C")]
    [ProgId("SolidWorksAras.Addin")]
    public class SwAddin : ISwAddin
    {
        #region Private Fields

        private ISldWorks? _swApp;
        private int _addinCookie;
        private ICommandManager? _cmdMgr;
        private TaskPaneHost? _taskPaneHost;
        private ITaskpaneView? _taskPaneView;
        private PluginSettings? _settings;

        // Command group IDs
        private const int MainCmdGroupId = 1;
        private const int MainItemId1 = 0;

        #endregion

        #region COM Registration

        /// <summary>
        /// Registers the add-in with Windows Registry for SolidWorks discovery.
        /// </summary>
        [ComRegisterFunction]
        public static void RegisterFunction(Type t)
        {
            try
            {
                var keyPath = @"SOFTWARE\SolidWorks\AddIns\{" + t.GUID.ToString() + "}";

                using (var key = Registry.LocalMachine.CreateSubKey(keyPath))
                {
                    key?.SetValue(null, 0); // Not loaded at startup (0 = manually load)
                    key?.SetValue("Title", "Aras Innovator");
                    key?.SetValue("Description", "Aras Innovator PLM Integration - Manage Parts, CAD Documents, and BOMs");
                }

                using (var key = Registry.CurrentUser.CreateSubKey(keyPath))
                {
                    key?.SetValue(null, 1); // Load at startup for current user
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Registration failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Unregisters the add-in from Windows Registry.
        /// </summary>
        [ComUnregisterFunction]
        public static void UnregisterFunction(Type t)
        {
            try
            {
                var keyPath = @"SOFTWARE\SolidWorks\AddIns\{" + t.GUID.ToString() + "}";

                Registry.LocalMachine.DeleteSubKeyTree(keyPath, false);
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Unregistration failed: {ex.Message}");
            }
        }

        #endregion

        #region ISwAddin Implementation

        /// <summary>
        /// Called when SolidWorks loads the add-in.
        /// </summary>
        public bool ConnectToSW(object thisSW, int cookie)
        {
            _swApp = (ISldWorks)thisSW;
            _addinCookie = cookie;

            // Load settings
            _settings = PluginSettings.Load();

            // Set up add-in callback
            _swApp.SetAddinCallbackInfo2(0, this, _addinCookie);

            // Get command manager
            _cmdMgr = _swApp.GetCommandManager(_addinCookie);

            // Create UI elements
            CreateCommandGroup();
            CreateTaskPane();

            // Subscribe to document events
            AttachDocumentEvents();

            return true;
        }

        /// <summary>
        /// Called when SolidWorks unloads the add-in.
        /// </summary>
        public bool DisconnectFromSW()
        {
            // Save settings
            _settings?.Save();

            // Remove Task Pane
            RemoveTaskPane();

            // Remove command group
            RemoveCommandGroup();

            // Detach events
            DetachDocumentEvents();

            // Release references
            _cmdMgr = null;
            _swApp = null;

            // Force garbage collection to release COM objects
            GC.Collect();
            GC.WaitForPendingFinalizers();

            return true;
        }

        #endregion

        #region Command Group

        private void CreateCommandGroup()
        {
            if (_cmdMgr == null) return;

            int[] cmdGroupErr = new int[1];
            bool ignorePrevious = false;

            // Check if command group already exists
            var existingGroup = _cmdMgr.GetCommandGroup(MainCmdGroupId);
            if (existingGroup != null)
            {
                // Remove old group if it exists
                _cmdMgr.RemoveCommandGroup2(MainCmdGroupId, false);
            }

            // Create command group
            var cmdGroup = _cmdMgr.CreateCommandGroup2(
                MainCmdGroupId,
                "Aras Innovator",
                "Aras Innovator PLM Integration",
                "Manage Parts, CAD Documents, and BOMs in Aras Innovator",
                -1, // Position
                ignorePrevious,
                ref cmdGroupErr);

            if (cmdGroup == null) return;

            // Add commands to the group
            int showPaneCmd = cmdGroup.AddCommandItem2(
                "Show Aras Panel",
                -1,
                "Show or hide the Aras Innovator task pane",
                "Show Aras Panel",
                0,  // Image index
                nameof(ShowTaskPaneCallback),
                nameof(ShowTaskPaneEnableCallback),
                MainItemId1,
                (int)swCommandItemType_e.swMenuItem | (int)swCommandItemType_e.swToolbarItem);

            // Activate the command group
            cmdGroup.HasToolbar = true;
            cmdGroup.HasMenu = true;
            cmdGroup.Activate();

            // Add to Tools menu
            var toolsMenu = _cmdMgr.GetMenuFromID((int)swDocumentTypes_e.swDocNONE, (int)swSelectType_e.swSelNOTHING);
        }

        private void RemoveCommandGroup()
        {
            _cmdMgr?.RemoveCommandGroup2(MainCmdGroupId, false);
        }

        /// <summary>
        /// Callback for the Show Task Pane command.
        /// </summary>
        public void ShowTaskPaneCallback()
        {
            if (_taskPaneView != null)
            {
                _taskPaneView.ShowView();
            }
        }

        /// <summary>
        /// Enable callback for the Show Task Pane command.
        /// </summary>
        public int ShowTaskPaneEnableCallback()
        {
            return 1; // Always enabled
        }

        #endregion

        #region Task Pane

        private void CreateTaskPane()
        {
            if (_swApp == null) return;

            // Create the WPF host control
            _taskPaneHost = new TaskPaneHost(_swApp, _settings!);

            // Create the task pane with the host control
            string[] bitmapPaths = new string[0];
            _taskPaneView = _swApp.CreateTaskpaneView3(
                bitmapPaths,
                "Aras Innovator");

            if (_taskPaneView != null)
            {
                // Add the WPF control to the task pane
                _taskPaneView.DisplayWindowFromHandlex64(_taskPaneHost.Handle.ToInt64());
            }
        }

        private void RemoveTaskPane()
        {
            if (_taskPaneView != null)
            {
                _taskPaneView.DeleteView();
                _taskPaneView = null;
            }

            if (_taskPaneHost != null)
            {
                _taskPaneHost.Dispose();
                _taskPaneHost = null;
            }
        }

        #endregion

        #region Document Events

        private void AttachDocumentEvents()
        {
            if (_swApp == null) return;

            // Subscribe to document open/close events
            // These will be used to update the workspace state
            ((SldWorks)_swApp).DocumentLoadNotify2 += OnDocumentLoaded;
            ((SldWorks)_swApp).FileCloseNotify += OnDocumentClosed;
            ((SldWorks)_swApp).ActiveDocChangeNotify += OnActiveDocumentChanged;
        }

        private void DetachDocumentEvents()
        {
            if (_swApp == null) return;

            try
            {
                ((SldWorks)_swApp).DocumentLoadNotify2 -= OnDocumentLoaded;
                ((SldWorks)_swApp).FileCloseNotify -= OnDocumentClosed;
                ((SldWorks)_swApp).ActiveDocChangeNotify -= OnActiveDocumentChanged;
            }
            catch
            {
                // Ignore errors during cleanup
            }
        }

        private int OnDocumentLoaded(string docPathName)
        {
            _taskPaneHost?.OnDocumentLoaded(docPathName);
            return 0;
        }

        private int OnDocumentClosed(string docPathName)
        {
            _taskPaneHost?.OnDocumentClosed(docPathName);
            return 0;
        }

        private int OnActiveDocumentChanged()
        {
            _taskPaneHost?.OnActiveDocumentChanged();
            return 0;
        }

        #endregion

        #region Public Properties

        /// <summary>
        /// Gets the SolidWorks application instance.
        /// </summary>
        public ISldWorks? SwApp => _swApp;

        /// <summary>
        /// Gets the plugin settings.
        /// </summary>
        public PluginSettings? Settings => _settings;

        #endregion
    }
}
