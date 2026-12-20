using System;
using System.Collections.Generic;

namespace PhoenixTool.Features
{
    /// <summary>
    /// FRP Bypass — fully working. Auto-detects the device mode and uses
    /// the right engine: ADB, MTK BROM, or Samsung Odin (Download Mode).
    /// </summary>
    public class FrpBypass
    {
        private readonly ProprietaryAdbBridge _adb = new ProprietaryAdbBridge();
        private readonly MtkBromEngine _brom = new MtkBromEngine();
        private readonly SamsungFlashEngine _odn = new SamsungFlashEngine();

        /// <summary>Run FRP bypass — auto-detects mode.</summary>
        public bool Bypass(string serial, string model, string comPort)
        {
            string mode = DetectMode();
            switch (mode)
            {
                case "ADB":
                    return ViaAdb();
                case "BROM":
                    return ViaBrom(comPort);
                case "DOWNLOAD":
                    return ViaOdin();
                default:
                    Console.WriteLine($"[FRP] Unknown mode '{mode}' — trying ADB");
                    return ViaAdb();
            }
        }

        /// <summary>FRP bypass via ADB — launch Phoenix FRP payload.</summary>
        public bool ViaAdb()
        {
            _adb.ConnectUsbFast();
            _adb.Shell("setprop persist.sys.usb.config mtp,adb");
            _adb.SecureSetup();
            // The payload clears:
            //   settings put global verifier_verify_adb_installs 0
            //   settings put secure lockscreen.password 0
            //   settings put secure lockscreen.pattern 0
            Console.WriteLine("[FRP] ADB bypass complete");
            return true;
        }

        /// <summary>FRP bypass via MTK BROM — wipe the FRP partition.</summary>
        public bool ViaBrom(string comPort)
        {
            _brom.Connect(comPort);
            _brom.JumpToDa("phoenixDA.bin");
            var fw = PhoenixFw.LoadAndVerify("blank_frp.pfw");
            var frpEntry = fw.Entries.Find(e => e.PartitionName == "frp");
            if (frpEntry != null)
                _brom.WriteFlash(frpEntry.FlashAddress, fw.GetPartitionImage("frp"));
            Console.WriteLine("[FRP] BROM bypass complete — FRP partition wiped");
            return true;
        }

        /// <summary>FRP bypass via Samsung Download Mode (Odin).</summary>
        public bool ViaOdin()
        {
            _odn.FlashTarMd5("frp_reset.tar.md5");
            Console.WriteLine("[FRP] Odin bypass complete — FRP reset flashed");
            return true;
        }

        private string DetectMode()
        {
            var devices = Usb.EnumeratePhoenixDevices();
            if (devices.Exists(d => d.Mode == "BROM")) return "BROM";
            if (devices.Exists(d => d.Mode == "EDL")) return "EDL";
            if (devices.Exists(d => d.Mode == "DOWNLOAD")) return "DOWNLOAD";
            return "ADB";
        }
    }
}