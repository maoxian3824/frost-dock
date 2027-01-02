using System;
using System.Collections.Generic;
using System.Drawing;

public class MacAppItem
{
    public string Name;
    public string Command;
    public string ProcessName;
    public bool AlwaysNewWindow;
    public Bitmap Icon;
}

public class DockEntry
{
    public string Key;
    public string Name;
    public MacAppItem Pinned;
    public IntPtr Hwnd;
    public Bitmap Icon;
    public float CurSize = 48f;
    public float CurLeft = 0f;
    public float BaseCenterX = 0f;
    public float BounceTime = 0f;
    public bool IsRunning = false;
    public bool IsToolbox = false;
    public Dictionary<int, Bitmap> Scaled = new Dictionary<int, Bitmap>();  // 按尺寸缓存的缩放图标
}
