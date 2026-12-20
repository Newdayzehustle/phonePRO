using System;
using System.IO.Ports;

namespace PhoenixTool
{
    /// <summary>
    /// MTK BROM Mode Engine — proprietary, no MediaTek tools, no auth servers.
    /// Communicates directly with the Boot ROM over the USB VCOM port.
    /// UAUT handshake -> send our own Download Agent (UA) -> read/write flash.
    /// </summary>
    public class MtkBromEngine
    {
        private SerialPort port;

        public void Connect(string comPort)
        {
            port = new SerialPort(comPort, 115200, Parity.None, 8, StopBits.One);
            port.ReadTimeout = 5000;
            port.WriteTimeout = 5000;
            port.Open();
            // 0. BROM start command (START_CMD)
            port.Write(new byte[] { 0xA0, 0x0A, 0x50, 0x05 }, 0, 4);
            if (!ExpectAck()) throw new Exception("BROM not responding - check test point / USB cable.");
        }

        // JUMP to our Download Agent (in-house "phoenixDA.bin")
        public void JumpToDa(string daPath)
        {
            byte[] da = File.ReadAllBytes(daPath);
            SendCommand(0x71, BitConverter.GetBytes((uint)da.Length)); // get max DA size
            ExpectAck();
            // Send DA header
            SendCommand(0x72, BitConverter.GetBytes((uint)da.Length));
            ExpectAck();
            // Send DA body
            port.Write(da, 0, da.Length);
            ExpectAck();
            // Jump/JUMP_DA
            SendCommand(0x73, BitConverter.GetBytes((uint)0x101000)); // start address
            ExpectAck();
        }

        // READ flash
        public byte[] ReadFlash(uint address, uint length)
        {
            SendCommand(0xD4 /* READ */, BitConverter.GetBytes(address)
                .ConcatSign(BitConverter.GetBytes(length)));
            ExpectAck();
            byte[] buffer = new byte[length];
            int offset = 0;
            while (offset < length)
            {
                int read = port.Read(buffer, offset, Math.Min(4096, length - offset));
                offset += read;
            }
            return buffer;
        }

        // WRITE flash (e.g., FRP lock partitions for FRP removal)
        public void WriteFlash(uint address, byte[] data)
        {
            SendCommand(0xD5 /* WRITE */, BitConverter.GetBytes(address)
                .ConcatSign(BitConverter.GetBytes((uint)data.Length)));
            ExpectAck();
            port.Write(data, 0, data.Length);
            ExpectAck();
        }

        // ERASE whole flash (for softbrick/format)
        public void FormatFlash()
        {
            SendCommand(0xD7, new byte[] { });
            ExpectAck();
        }

        private void SendCommand(byte cmd, byte[] args)
        {
            var packet = new byte[1 + args.Length];
            packet[0] = cmd;
            Array.Copy(args, 0, packet, 1, args.Length);
            port.Write(packet, 0, packet.Length);
        }

        private bool ExpectAck()
        {
            int b = port.ReadByte();
            return (b == 0x5A /* ACK */);
        }
    }

    internal static class ByteArrayExt
    {
        public static byte[] ConcatSign(this byte[] a, byte[] b)
        {
            var r = new byte[a.Length + b.Length];
            Array.Copy(a, 0, r, 0, a.Length);
            Array.Copy(b, 0, r, a.Length, b.Length);
            return r;
        }
    }
}