using CoreAudio; // Imported via NuGet
using System;
using System.Data;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AudioOutputToggler
{
    public partial class Form1 : Form
    {
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private MMDeviceEnumerator _deviceEnumerator;

        public Form1()
        {
            InitializeComponent();

            // Initialize the CoreAudio enumerator
            _deviceEnumerator = new MMDeviceEnumerator(Guid.NewGuid());

            _trayMenu = new ContextMenuStrip();

            _trayMenu.Items.Add("Loading...");

            // Recalculate menu items before it pops open
            _trayMenu.Opening += (sender, e) => BuildTrayMenu();

            _trayIcon = new NotifyIcon
            {
                Text = "Audio Output Toggler",
                Icon = GetWindowsSpeakerIcon(),
                ContextMenuStrip = _trayMenu,
                Visible = true
            };

            // Hide the main window form completely from the user
            this.WindowState = FormWindowState.Minimized;
            this.ShowInTaskbar = false;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // Hide the window completely before it can paint on screen
            this.Visible = false;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern int ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[] phiconLarge, IntPtr[] phiconSmall, int nIcons);

        private Icon GetWindowsSpeakerIcon()
        {
            try
            {
                IntPtr[] smallIcons = new IntPtr[1];
                // Index 168 in shell32.dll is usually the classic Windows volume/speaker icon
                ExtractIconEx("shell32.dll", 168, null, smallIcons, 1);

                if (smallIcons[0] != IntPtr.Zero)
                {
                    return Icon.FromHandle(smallIcons[0]);
                }
            }
            catch { /* Fallback to default if something fails */ }

            return SystemIcons.Application;
        }


        private void BuildTrayMenu()
        {
            // Clear the previous items so we don't just stack duplicate lines forever
            _trayMenu.Items.Clear();

            // 1. Get the single device that Windows currently considers the true system default
            MMDevice currentDefault = null;
            try
            {
                currentDefault = _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
            }
            catch
            {
                /* No default device found or active */
            }

            // 2. Fetch all active playback devices
            MMDeviceCollection devices = _deviceEnumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

            foreach (var device in devices)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(device.DeviceFriendlyName);
                item.Click += (sender, e) => SwitchAudioDevice(device);

                // If this device's unique hardware ID matches the system default ID, check it!
                if (currentDefault != null && device.ID == currentDefault.ID)
                {
                    item.Checked = true;
                }

                _trayMenu.Items.Add(item);
            }

            // 3. Add our classic separator and Quit actions
            _trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem quitItem = new ToolStripMenuItem("Quit", null, (sender, e) =>
            {
                _trayIcon?.Dispose();
                Application.Exit();
            });
            _trayMenu.Items.Add(quitItem);
        }

        private void SwitchAudioDevice(MMDevice targetDevice)
        {
            try
            {
                _deviceEnumerator.SetDefaultAudioEndpoint(targetDevice);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error switching device: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}