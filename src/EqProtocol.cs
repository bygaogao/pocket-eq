using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace PocketEQ
{
    internal interface IEqTransport
    {
        void Send(byte[] report);
        int Receive(byte[] report, int timeoutMs);
    }

    // DX1 II Windows HID reports have one report-ID byte and a 16-byte payload.
    // Protocol facts from https://github.com/gjcourt/toppingctl, independently implemented here.
    // The command vocabulary is closed. There is no arbitrary parameter writer.
    internal static class EqProtocol
    {
        internal const int Length = 17;
        const int Enable = -1, Slot = -2;
        internal static byte[] Packet(int command)
        {
            if (command < Slot || command > 3)
                throw new ArgumentOutOfRangeException("command");
            var report = new byte[Length];
            report[1] = 0x22;
            report[2] = 0x33;
            report[4] = 1;
            report[5] = 1;
            report[14] = 0x66;
            report[15] = 0x77;
            if (command < 0)
            {
                report[3] = 0x10;
                report[6] = 0x12;
                report[7] = (byte)(command == Enable ? 4 : 6);
            }
            else
            {
                report[3] = 0x20;
                report[6] = 0x11;
                report[7] = 0x0E;
                if (command == 0)
                    report[8] = report[9] = report[10] = report[11] = 255;
                else
                    report[11] = (byte)(command - 1);
            }

            return report;
        }

        static int Query(IEqTransport port, int command)
        {
            if (command != Enable && command != Slot)
                throw new ArgumentOutOfRangeException("command");
            var request = Packet(command);
            port.Send(request);
            var reply = new byte[Length];
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 450)
            {
                int n = port.Receive(reply, Math.Max(1, 450 - (int)watch.ElapsedMilliseconds));
                // Skip idle, unsolicited and unrelated frames when TOPPING Home is open.
                if (n != Length || reply[0] != 0 || reply[1] != 0x22 || reply[2] != 0x33 || reply[3] != 0x10 || reply[4] != 1 || reply[5] != 1 || reply[6] != 0x12 || reply[7] != request[7] || reply[14] != 0x66 || reply[15] != 0x77)
                    continue;
                return (reply[8] << 24) | (reply[9] << 16) | (reply[10] << 8) | reply[11];
            }

            throw new TimeoutException();
        }

        static int Read(IEqTransport port)
        {
            int enabled = Query(port, Enable);
            if (enabled < 0 || enabled > 255)
                throw new IOException("Invalid PEQ status");
            if ((enabled & 2) == 0)
                return 0;
            int slot = Query(port, Slot);
            return slot < 0 || slot > 2 ? 4 : slot + 1;
        }

        internal static int Exchange(IEqTransport port, Request request)
        {
            int current = Read(port);
            if (request == null || request.Destination == current)
                return current;
            // Abort a pending bypass if a knob, remote or another app changed EQ meanwhile.
            if (request.Destination == 0 && request.From != current)
                return current;
            port.Send(Packet(request.Destination));
            // Only retry the read. Never issue a second change when the acknowledgement is late.
            for (int i = 0; i < 3; i++)
            {
                Thread.Sleep(i == 0 ? 65 : 115);
                current = Read(port);
                if (current == request.Destination)
                    break;
            }

            return current;
        }
    }
}
