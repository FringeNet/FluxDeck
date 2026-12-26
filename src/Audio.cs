using System;
using System.Runtime.InteropServices;

namespace FluxDeck
{
    // Master controls on the Windows default devices. No recording or audio stream.
    internal static class Audio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, uint mask, out IntPtr collection);
            void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            void Activate(ref Guid iid, uint context, IntPtr args,
                [MarshalAs(UnmanagedType.Interface)] out IAudioEndpointVolume endpoint);
        }

        // The native method order is significant. Failed HRESULTs become exceptions.
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr callback);
            void UnregisterControlChangeNotify(IntPtr callback);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float db, IntPtr context);
            void SetMasterVolumeLevelScalar(float scalar, IntPtr context);
            void GetMasterVolumeLevel(out float db);
            void GetMasterVolumeLevelScalar(out float scalar);
            void SetChannelVolumeLevel(uint channel, float db, IntPtr context);
            void SetChannelVolumeLevelScalar(uint channel, float scalar, IntPtr context);
            void GetChannelVolumeLevel(uint channel, out float db);
            void GetChannelVolumeLevelScalar(uint channel, out float scalar);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        // Resolve on each call so changes to the default device take effect immediately.
        private static T WithEndpoint<T>(bool mic, Func<IAudioEndpointVolume, T> operation)
        {
            IMMDeviceEnumerator devices = null;
            IMMDevice device = null;
            IAudioEndpointVolume endpoint = null;
            try
            {
                devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                devices.GetDefaultAudioEndpoint(mic ? 1 : 0, 0, out device); // eConsole
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                device.Activate(ref iid, 23, IntPtr.Zero, out endpoint); // CLSCTX_ALL
                return operation(endpoint);
            }
            catch (Exception)
            {
                // Disconnected, unavailable or unsupported device.
                return default(T);
            }
            finally
            {
                if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                if (device != null) Marshal.ReleaseComObject(device);
                if (devices != null) Marshal.ReleaseComObject(devices);
            }
        }

        internal static bool? IsMuted(bool mic)
        {
            return WithEndpoint<bool?>(mic, endpoint => {
                bool muted;
                endpoint.GetMute(out muted);
                return muted;
            });
        }

        private static int Percent(IAudioEndpointVolume endpoint)
        {
            float value;
            endpoint.GetMasterVolumeLevelScalar(out value);
            return (int)Math.Round(value * 100f, MidpointRounding.AwayFromZero);
        }

        internal static int? Volume()
        {
            return WithEndpoint<int?>(false, endpoint => Percent(endpoint));
        }

        internal static bool Toggle(bool mic)
        {
            return WithEndpoint(mic, endpoint => {
                bool muted;
                endpoint.GetMute(out muted);
                endpoint.SetMute(!muted, IntPtr.Zero);
                return true;
            });
        }

        internal static bool ChangeVolume(int delta)
        {
            return WithEndpoint(false, endpoint => {
                long next = Math.Max(0L, Math.Min(100L, (long)Percent(endpoint) + delta));
                endpoint.SetMasterVolumeLevelScalar(next / 100f, IntPtr.Zero);
                return true;
            });
        }
    }
}
