# Writes sercomd.ico from Windows' own "Ports (COM & LPT)" icon (setupapi.dll, icon group 23),
# so the icon isn't stored in the repo. Called by build.cmd.
param([string]$Out = "$PSScriptRoot\sercomd.ico")

Add-Type -Namespace Native -Name Res -MemberDefinition @'
[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
public static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, int flags);
[DllImport("kernel32.dll")] public static extern bool FreeLibrary(IntPtr h);
[DllImport("kernel32.dll")] public static extern IntPtr FindResource(IntPtr h, IntPtr name, IntPtr type);
[DllImport("kernel32.dll")] public static extern IntPtr LoadResource(IntPtr h, IntPtr res);
[DllImport("kernel32.dll")] public static extern IntPtr LockResource(IntPtr data);
[DllImport("kernel32.dll")] public static extern int SizeofResource(IntPtr h, IntPtr res);

public static byte[] Get(IntPtr module, int id, int type) {
    IntPtr r = FindResource(module, (IntPtr)id, (IntPtr)type);
    if (r == IntPtr.Zero) throw new Exception("resource " + id + " (type " + type + ") not found");
    var bytes = new byte[SizeofResource(module, r)];
    Marshal.Copy(LockResource(LoadResource(module, r)), bytes, 0, bytes.Length);
    return bytes;
}
'@

$RT_ICON = 3; $RT_GROUP_ICON = 14
$dll = [Native.Res]::LoadLibraryEx("$env:WINDIR\System32\setupapi.dll", [IntPtr]::Zero, 0x22) # AS_DATAFILE | AS_IMAGE_RESOURCE
if ($dll -eq [IntPtr]::Zero) { throw "cannot load setupapi.dll" }
try {
    # Group resource: 6-byte header, then 14-byte entries ending in the RT_ICON id.
    # An .ico file is the same, except each entry is 16 bytes and ends in a file offset.
    $group = [Native.Res]::Get($dll, 23, $RT_GROUP_ICON)
    $count = [BitConverter]::ToUInt16($group, 4)
    $images = New-Object 'Collections.Generic.List[byte[]]'
    for ($i = 0; $i -lt $count; $i++) {
        $images.Add([Native.Res]::Get($dll, [BitConverter]::ToUInt16($group, 6 + $i * 14 + 12), $RT_ICON))
    }
    $ms = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter $ms
    $w.Write($group, 0, 6)
    $offset = 6 + 16 * $count
    for ($i = 0; $i -lt $count; $i++) {
        $w.Write($group, 6 + $i * 14, 12)
        $w.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($img in $images) { $w.Write($img) }
    [IO.File]::WriteAllBytes($Out, $ms.ToArray())
}
finally { [void][Native.Res]::FreeLibrary($dll) }
