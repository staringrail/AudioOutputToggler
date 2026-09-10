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
        private System.Windows.Forms.Timer _volumeCheckTimer;

        public Form1()
        {
            InitializeComponent();

            // Initialize CoreAudio enumerator
            _deviceEnumerator = new MMDeviceEnumerator(Guid.NewGuid());

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add("Loading...");

            // Recalculate menu items before opening
            _trayMenu.Opening += (sender, e) => BuildTrayMenu();

            _trayIcon = new NotifyIcon
            {
                Text = "Audio Output Toggler",
                Icon = GetWindowsSpeakerIcon(),
                ContextMenuStrip = _trayMenu,
                Visible = true
            };

            // Hide main window form
            this.WindowState = FormWindowState.Minimized;
            this.ShowInTaskbar = false;

            // Start passive background mic level enforcement
            InitializeVolumeTimer();
        }

        private void InitializeVolumeTimer()
        {
            _volumeCheckTimer = new System.Windows.Forms.Timer();
            _volumeCheckTimer.Interval = 5000; // Run every 5 seconds
            _volumeCheckTimer.Tick += EnforceDefaultMicrophoneVolume;
            _volumeCheckTimer.Start();

            // Run an immediate check on startup
            EnforceDefaultMicrophoneVolume(this, EventArgs.Empty);
        }

        private void EnforceDefaultMicrophoneVolume(object sender, EventArgs e)
        {
            try
            {
                // Capture fetches input (microphone) devices
                MMDevice currentMic = _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);

                if (currentMic != null)
                {
                    // MasterVolumeLevelScalar ranges from 0.0f (0%) to 1.0f (100%)
                    if (currentMic.AudioEndpointVolume.MasterVolumeLevelScalar < 1.0f)
                    {
                        currentMic.AudioEndpointVolume.MasterVolumeLevelScalar = 1.0f;
                    }
                }
            }
            catch
            {
                /* Safe fallback if no microphone is plugged in */
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            this.Visible = false;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern int ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[] phiconLarge, IntPtr[] phiconSmall, int nIcons);

        private Icon GetWindowsSpeakerIcon()
        {
            try
            {
                IntPtr[] smallIcons = new IntPtr[1];
                ExtractIconEx("shell32.dll", 168, null, smallIcons, 1);

                if (smallIcons[0] != IntPtr.Zero)
                {
                    return Icon.FromHandle(smallIcons[0]);
                }
            }
            catch { /* Fallback */ }

            return SystemIcons.Application;
        }

        private void BuildTrayMenu()
        {
            _trayMenu.Items.Clear();

            // 1. Microphone Volume Header Section
            try
            {
                MMDevice currentMic = _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                if (currentMic != null)
                {
                    int currentVol = (int)(currentMic.AudioEndpointVolume.MasterVolumeLevelScalar * 100);

                    ToolStripMenuItem micHeader = new ToolStripMenuItem($"Mic: {currentMic.DeviceFriendlyName} ({currentVol}%)")
                    {
                        Enabled = false // Disabled so it serves as a non-clickable status label
                    };
                    _trayMenu.Items.Add(micHeader);
                    _trayMenu.Items.Add(new ToolStripSeparator());
                }
            }
            catch
            {
                ToolStripMenuItem micHeader = new ToolStripMenuItem("Mic: None Detected") { Enabled = false };
                _trayMenu.Items.Add(micHeader);
                _trayMenu.Items.Add(new ToolStripSeparator());
            }

            // 2. Original Playback Output Toggler Logic
            MMDevice currentDefaultOutput = null;
            try
            {
                currentDefaultOutput = _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
            }
            catch
            {
                /* No active output device found */
            }

            MMDeviceCollection devices = _deviceEnumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

            foreach (var device in devices)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(device.DeviceFriendlyName);
                item.Click += (sender, e) => SwitchAudioDevice(device);

                if (currentDefaultOutput != null && device.ID == currentDefaultOutput.ID)
                {
                    item.Checked = true;
                }

                _trayMenu.Items.Add(item);
            }

            // 3. Quit Option
            _trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem quitItem = new ToolStripMenuItem("Quit", null, (sender, e) =>
            {
                _volumeCheckTimer?.Stop();
                _volumeCheckTimer?.Dispose();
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