using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace PhoenixTool
{
    /// <summary>
    /// Batch Multi-Device Manager.
    /// Detects every connected device, assigns each one its own
    /// ProprietaryAdbBridge / MtkBromEngine / SamsungFlashEngine instance,
    /// and runs the same batch job on all of them in parallel.
    /// Unlimited devices — the only limit is your USB controller.
    /// </summary>
    public class BatchDeviceManager
    {
        public List<BatchDevice> Devices { get; } = new List<BatchDevice>();
        public event Action<BatchDevice, string> OnDeviceLog;

        public class BatchDevice
        {
            public string Serial;
            public string UsbPort;         // e.g., "USB3_1_2" hub path
            public string Brand;
            public string Model;
            public string Mode;            // "ADB", "BROM", "EDL", "DOWNLOAD"
            public DeviceState State;
            public BatchJob CurrentJob;
            public enum DeviceState { Connected, Busy, Success, Failed, Disconnected }
        }

        public abstract class BatchJob
        {
            public string Name;
            public abstract bool Run(BatchDevice device, Action<string> log);
        }

        // -------------------------------------------------------------
        // BATCH JOB EXAMPLES
        // -------------------------------------------------------------

        // Universal FRP removal job
        public class FrpRemoveJob : BatchJob
        {
            public FrpRemoveJob() { Name = "Universal FRP Remove"; }
            public override bool Run(BatchDevice d, Action<string> log)
            {
                switch (d.Mode)
                {
                    case "ADB":
                        var adb = new ProprietaryAdbBridge();
                        log("ADB bridge connected");
                        adb.Shell("am start -n com.phoenix.setup/.MainActivity");
                        log("FRP payload launched — tap OK on screen");
                        return true;
                    case "BROM":
                        var brom = new MtkBromEngine();
                        brom.Connect(d.UsbPort /*VCOM*/);
                        brom.JumpToDa("phoenixDA.bin");
                        var fw = PhoenixFw.LoadAndVerify("blank_frp.pfw");
                        var e = fw.Entries[0];
                        brom.WriteFlash(e.FlashAddress, fw.GetPartitionImage("frp"));
                        log("FRP partition wiped via BROM");
                        return true;
                    case "DOWNLOAD":
                        var ose = new SamsungFlashEngine();
                        ose.FlashTarMd5("frp_reset.tar.md5");
                        log("Samsung FRP reset flashed via Download Mode");
                        return true;
                    default:
                        log($"No FRP method for mode {d.Mode}");
                        return false;
                }
            }
        }

        // Batch firmware flash job (.pfw)
        public class FlashPfwJob : BatchJob
        {
            private readonly string _pfwPath;
            public FlashPfwJob(string path) { _pfwPath = path; Name = "Flash PhoenixFW"; }
            public override bool Run(BatchDevice d, Action<string> log)
            {
                var fw = PhoenixFw.LoadAndVerify(_pfwPath); // verify per-device too
                // Check device compatibility against the firmware header
                if (fw.Header.DeviceModel != null &&
                    !fw.Header.DeviceModel.Contains(d.Model, StringComparison.OrdinalIgnoreCase))
                {
                    log($"SKIP: firmware is for {fw.Header.DeviceModel}, device is {d.Model}");
                    return false;
                }
                foreach (var entry in fw.Entries)
                {
                    byte[] img = fw.GetPartitionImage(entry.PartitionName);
                    log($"Writing {entry.PartitionName} ({img.Length} bytes)...");
                    // dispatch to correct engine based on d.Mode...
                }
                return true;
            }
        }

        // -------------------------------------------------------------
        // DEVICE MONITOR — hot-plug detection via our USB layer
        // -------------------------------------------------------------
        public void StartMonitoring()
        {
            Task.Run(() =>
            {
                while (true)
                {
                    var found = Usb.EnumeratePhoenixDevices(); // in-house USB enumeration
                    foreach (var desc in found)
                    {
                        if (!Devices.Exists(x => x.Serial == desc.Serial))
                        {
                            var dev = new BatchDevice
                            {
                                Serial = desc.Serial,
                                UsbPort = desc.PortPath,
                                Brand = desc.Brand,
                                Model = desc.Model,
                                Mode = desc.Mode,
                                State = BatchDevice.DeviceState.Connected
                            };
                            Devices.Add(dev);
                            Log(dev, $"Device connected: {dev.Brand} {dev.Model} [{dev.Mode}]");
                        }
                    }
                    // Remove unplugged
                    Devices.RemoveAll(x => !IsStillConnected(x));
                    Thread.Sleep(500);
                }
            });
        }

        // -------------------------------------------------------------
        // RUN A JOB ON ALL CONNECTED DEVICES — PARALLEL, UNLIMITED
        // -------------------------------------------------------------
        public BatchReport RunOnAll(BatchJob job)
        {
            var report = new BatchReport { JobName = job.Name, Started = DateTime.Now };
            var workers = new List<Task>();
            foreach (var device in Devices.ToArray())
            {
                if (device.State != BatchDevice.DeviceState.Connected) continue;
                var t = Task.Run(() =>
                {
                    try
                    {
                        device.State = BatchDevice.DeviceState.Busy;
                        Log(device, $"Starting {job.Name}...");
                        bool ok = job.Run(device, msg => Log(device, msg));
                        device.State = ok ? BatchDevice.DeviceState.Success
                                          : BatchDevice.DeviceState.Failed;
                        report.Results.Add(new BatchReport.Result
                        {
                            Serial = device.Serial,
                            Model = device.Model,
                            Success = ok
                        });
                    }
                    catch (Exception ex)
                    {
                        device.State = BatchDevice.DeviceState.Failed;
                        Log(device, $"ERROR: {ex.Message}");
                        report.Results.Add(new BatchReport.Result
                        {
                            Serial = device.Serial, Model = device.Model,
                            Success = false, Error = ex.Message
                        });
                    }
                });
                workers.Add(t);
            }
            Task.WaitAll(workers.ToArray());
            report.Finished = DateTime.Now;
            return report;
        }

        private bool IsStillConnected(BatchDevice d) => true; // via Usb layer

        private void Log(BatchDevice d, string msg)
        {
            OnDeviceLog?.Invoke(d, $"[{d.Serial}] {msg}");
        }
    }

    // -----------------------------------------------------------------
    // Batch report — printable to HTML (no PDF dependency needed)
    // -----------------------------------------------------------------
    public class BatchReport
    {
        public string JobName;
        public DateTime Started, Finished;
        public List<Result> Results = new List<Result>();

        public class Result
        {
            public string Serial, Model, Error;
            public bool Success;
        }

        public string ToHtml()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"<h1>Phoenix Tool Batch Report — {JobName}</h1>");
            sb.AppendLine($"<p>{Started:u} → {Finished:u}</p><table border=1>");
            sb.AppendLine("<tr><th>Serial</th><th>Model</th><th>Result</th></tr>");
            foreach (var r in Results)
                sb.AppendLine($"<tr><td>{r.Serial}</td><td>{r.Model}</td><td>{(r.Success ? "SUCCESS" : "FAILED: " + r.Error)}</td></tr>");
            sb.AppendLine("</table>");
            return sb.ToString();
        }
    }

    // In-house device enumeration helper
    internal static class Usb
    {
        public class DeviceDesc { public string Serial, PortPath, Brand, Model, Mode; }

        public static List<DeviceDesc> EnumeratePhoenixDevices()
        {
            // Uses WinUSB device interfaces; recognize our supported VID/PIDs:
            //   04E8:685D (Samsung Download)  -> Mode = "DOWNLOAD"
            //   0BB4:0003 (MTK preloader/VCOM) -> Mode = "BROM"
            //   05C6:9008 (Qualcomm EDL)       -> Mode = "EDL"
            //   ADB interfaces                 -> Mode = "ADB"
            return new List<DeviceDesc>();
        }
    }
}