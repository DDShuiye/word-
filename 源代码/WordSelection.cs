using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CSharp.RuntimeBinder;

internal sealed class WordSelection
{
    public IntPtr Window;
    public int Story;
    public int Start;
    public int End;
    public string Selected;
    public string Before;
    public string After;
    public Rectangle Bounds;
    public Rectangle Viewport;

    public bool Matches(WordSelection other)
    {
        return other != null && Window == other.Window && Story == other.Story
            && Start == other.Start && End == other.End
            && Selected == other.Selected && Before == other.Before && After == other.After;
    }

    public string CacheKey
    {
        get { return Before + "\0" + Selected + "\0" + After; }
    }
}

internal sealed class WordReader
{
    private const int ContextCharacters = 700;
    private IntPtr cachedPane;
    private IntPtr cachedWindow;
    private object wordWindow;

    public WordSelection Read()
    {
        IntPtr foreground = GetForegroundWindow();
        if (ClassName(foreground) != "OpusApp")
        {
            Forget();
            return null;
        }

        if (MouseIsSelecting()) return null;
        if (foreground != cachedWindow || !IsWindowVisible(cachedPane))
        {
            Forget();
            cachedWindow = foreground;
            AttachDocumentPane(foreground);
            if (wordWindow == null && IsWps(foreground))
            {
                try { AttachWps(foreground); }
                catch (COMException) { return null; }
                catch (RuntimeBinderException) { return null; }
            }
        }

        if (wordWindow == null) return null;
        try
        {
            return ReadSelection(wordWindow, cachedPane);
        }
        catch (COMException)
        {
            Forget();
            return null;
        }
        catch (RuntimeBinderException)
        {
            Forget();
            return null;
        }
    }

    private static bool IsWps(IntPtr window)
    {
        int processId;
        GetWindowThreadProcessId(window, out processId);
        try
        {
            using (Process process = Process.GetProcessById(processId))
                return process.ProcessName.Equals("wps", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    private void AttachDocumentPane(IntPtr foreground)
    {
        EnumChildWindows(foreground, (child, data) =>
        {
            if (ClassName(child) != "_WwG" || !IsWindowVisible(child)) return true;
            Guid dispatch = new Guid("00020400-0000-0000-C000-000000000046");
            object window;
            if (AccessibleObjectFromWindow(child, 0xFFFFFFF0, ref dispatch, out window) != 0
                || window == null) return true;
            cachedPane = child;
            wordWindow = window;
            return false;
        }, IntPtr.Zero);
    }

    private void AttachWps(IntPtr foreground)
    {
        dynamic app = Marshal.GetActiveObject("KWPS.Application");
        dynamic window = null;
        try
        {
            window = app.ActiveWindow;
            if (window == null) return;
            var handle = new IntPtr(Convert.ToInt64(window.Hwnd));
            if (GetAncestor(handle, 2) != foreground) return;
            cachedPane = handle;
            wordWindow = window;
            window = null;
        }
        finally
        {
            Release(window);
            Release(app);
        }
    }

    private WordSelection ReadSelection(dynamic window, IntPtr pane)
    {
        dynamic selection = window.Selection;
        dynamic range = selection.Range;
        try
        {
            int start = range.Start;
            int end = range.End;
            // wdSelectionNormal is a contiguous text selection.
            if (start >= end || (int)selection.Type != 2) return null;

            string selected = Clean(range.Text as string);
            if (selected.Length == 0) return null;

            Rectangle bounds;
            if (!TryGetPoint(window, range, out bounds))
            {
                dynamic last = range.Duplicate;
                try
                {
                    last.Start = end - 1;
                    if (!TryGetPoint(window, last, out bounds)) return null;
                }
                finally { Release(last); }
            }

            NativeRect rect;
            if (!GetWindowRect(pane, out rect)) return null;
            Rectangle viewport = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (!viewport.IntersectsWith(bounds)) return null;

            return new WordSelection
            {
                Window = pane,
                Story = range.StoryType,
                Start = start,
                End = end,
                Selected = selected,
                Before = ReadContext(range, start, true),
                After = ReadContext(range, end, false),
                Bounds = bounds,
                Viewport = viewport
            };
        }
        finally
        {
            Release(range);
            Release(selection);
        }
    }

    private static string ReadContext(dynamic selection, int edge, bool before)
    {
        dynamic context = selection.Duplicate;
        // Keep the surrounding prose from the selected passage, including both
        // sides of a word in the middle of a sentence.
        dynamic paragraphs = null;
        dynamic paragraph = null;
        dynamic bounds = null;
        try
        {
            context.SetRange(edge, edge);
            paragraphs = context.Paragraphs;
            paragraph = paragraphs.Item(1);
            bounds = paragraph.Range;
            if (before) context.Start = Math.Max((int)bounds.Start, edge - ContextCharacters);
            else context.End = Math.Min((int)bounds.End, edge + ContextCharacters);
            return Clean(context.Text as string);
        }
        finally
        {
            Release(bounds);
            Release(paragraph);
            Release(paragraphs);
            Release(context);
        }
    }

    internal static string Clean(string text)
    {
        return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n')
            .Replace('\v', '\n').Replace("\a", "").Replace("\0", "").Trim();
    }

    private static bool TryGetPoint(dynamic window, object range, out Rectangle bounds)
    {
        int left = 0, top = 0, width = 0, height = 0;
        try
        {
            window.GetPoint(ref left, ref top, ref width, ref height, range);
            bounds = new Rectangle(left, top, Math.Max(width, 1), Math.Max(height, 1));
            return true;
        }
        catch (COMException)
        {
            bounds = Rectangle.Empty;
            return false;
        }
    }

    public void Forget()
    {
        Release(wordWindow);
        wordWindow = null;
        cachedWindow = IntPtr.Zero;
        cachedPane = IntPtr.Zero;
    }

    private static void Release(object value)
    {
        if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
    }

    private static bool MouseIsSelecting()
    {
        return GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
    }

    private static string ClassName(IntPtr window)
    {
        if (window == IntPtr.Zero) return "";
        var buffer = new StringBuilder(128);
        GetClassName(window, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private delegate bool EnumWindowProc(IntPtr window, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr window, uint id, ref Guid iid,
        [MarshalAs(UnmanagedType.IDispatch)] out object value);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out NativeRect rectangle);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int maximum);
}
