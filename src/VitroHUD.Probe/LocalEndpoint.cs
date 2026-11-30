using System.Runtime.InteropServices;

internal static class LocalEndpoint
{
    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(nint table, ref int size, bool sorted, int family, int tableClass, uint reserved);

    // Bind a discovered debug port to the same original window's process.
    // A stale profile file must never redirect commands to some other listener.
    internal static bool OwnedBy(int port, int processId) => PortsOwnedBy(processId).Contains(port);

    internal static List<int> PortsOwnedBy(int processId)
    {
        var result = new List<int>();
        if (processId <= 0) return result;
        const uint ErrorInsufficientBuffer = 122;
        var size = 0;
        var status = GetExtendedTcpTable(0, ref size, false, 2, 3, 0); // IPv4, TCP_TABLE_OWNER_PID_LISTENER
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (status != 0 && status != ErrorInsufficientBuffer) return result;
            if (size < 4 || size > 4_000_000) return result;
            var capacity = Math.Min(4_000_000, size + 24 * 16);
            var table = Marshal.AllocHGlobal(capacity);
            try
            {
                size = capacity;
                status = GetExtendedTcpTable(table, ref size, false, 2, 3, 0);
                if (status == ErrorInsufficientBuffer) continue;
                if (status != 0) return result;
                var count = Marshal.ReadInt32(table);
                if (count < 0 || count > (size - 4) / 24) return result;
                for (var i = 0; i < count; i++)
                {
                    var row = table + 4 + i * 24;
                    var encoded = Marshal.ReadInt32(row, 8);
                    var rowPort = ((encoded & 255) << 8) | ((encoded >> 8) & 255);
                    if (rowPort >= 1024 && Marshal.ReadInt32(row, 20) == processId
                        && Marshal.ReadInt32(row, 4) == 0x0100007f) result.Add(rowPort);
                }
                return result;
            }
            finally { Marshal.FreeHGlobal(table); }
        }
        return result;
    }
}
