using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;

namespace AppBridgeUsb
{
    internal enum UsbFinding { Unknown, NothingSeen, DebuggingOff, DriverProblem, AdbSilent, WirelessOnly }

    internal sealed class UsbEntity
    {
        internal string DeviceId { get; set; }
        internal string ClassGuid { get; set; }
        internal string[] CompatibleIds { get; set; }
        internal uint ErrorCode { get; set; }
    }

    // Explains an empty ADB list by asking Windows what is plugged in.
    internal static class UsbDiagnosis
    {
        // USB interface descriptor that every Android device exposes while USB debugging is on.
        private const string AdbInterface = "Class_ff&SubClass_42&Prot_01";
        private const string PortableDeviceClass = "{eec5ad98-8080-425f-922a-dabf3de3f69a}";
        private const string AppleVendor = "VID_05AC";

        internal static UsbFinding Run()
        {
            try { return Classify(ReadConnectedUsb()); }
            catch (ManagementException) { return UsbFinding.Unknown; }
            catch (COMException) { return UsbFinding.Unknown; }
            catch (UnauthorizedAccessException) { return UsbFinding.Unknown; }
        }

        internal static UsbFinding Classify(IEnumerable<UsbEntity> entities)
        {
            bool portable = false, debugging = false, working = false;
            foreach (UsbEntity entity in entities)
            {
                if (HasAdbInterface(entity))
                {
                    debugging = true;
                    if (entity.ErrorCode == 0) working = true;
                }
                else if (String.Equals(entity.ClassGuid, PortableDeviceClass, StringComparison.OrdinalIgnoreCase) &&
                    (entity.DeviceId ?? "").IndexOf(AppleVendor, StringComparison.OrdinalIgnoreCase) < 0)
                    portable = true;
            }
            if (debugging) return working ? UsbFinding.AdbSilent : UsbFinding.DriverProblem;
            return portable ? UsbFinding.DebuggingOff : UsbFinding.NothingSeen;
        }

        private static bool HasAdbInterface(UsbEntity entity)
        {
            foreach (string id in entity.CompatibleIds ?? new string[0])
                if (id != null && id.IndexOf(AdbInterface, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static List<UsbEntity> ReadConnectedUsb()
        {
            List<UsbEntity> entities = new List<UsbEntity>();
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, ClassGuid, CompatibleID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB%'"))
            {
                searcher.Options.Timeout = TimeSpan.FromSeconds(8);
                using (ManagementObjectCollection found = searcher.Get())
                    foreach (ManagementObject item in found)
                        using (item)
                            entities.Add(new UsbEntity {
                                DeviceId = item["DeviceID"] as string,
                                ClassGuid = item["ClassGuid"] as string, CompatibleIds = item["CompatibleID"] as string[],
                                ErrorCode = Convert.ToUInt32(item["ConfigManagerErrorCode"] ?? 0u)
                            });
            }
            return entities;
        }
    }
}
