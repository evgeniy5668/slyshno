using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
 void List(int flow,int state,out Group g);
 void Default(int flow,int role,out Device device);
 void ById([MarshalAs(UnmanagedType.LPWStr)]string id,out Device device);
}
[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Meter { void Peak(out float value); }
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Group { void Count(out int n); void Item(int i,out Device d); }
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device { void Activate(ref Guid id,int ctx,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object c); void Props(int mode,out Props p); void Id([MarshalAs(UnmanagedType.LPWStr)]out string id); }
[ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Props { void Count();void At();void Get(ref Key key,out Variant v); }
[StructLayout(LayoutKind.Sequential)] struct Key { public Guid id;public int index; }
[StructLayout(LayoutKind.Explicit,Size=24)] struct Variant { [FieldOffset(0)]public short type;[FieldOffset(8)]public IntPtr ptr; }
[ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client {
 void Init(int mode,int flags,long duration,long periodicity,IntPtr format,IntPtr session);
 void Size(); void Latency(); void Padding(); void Supported(); void Mix(out IntPtr f); void Period();
 void Start();void Stop(); void Reset();void Event();void Service(ref Guid id,out Capture c);
}
[ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Capture { void Get(out IntPtr p,out int frames,out int flags,out long pos,out long time);void Release(int frames);void Next(out int frames); }

