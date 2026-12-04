"""Records one window of a running process into a GIF, without needing it on top.

    py -3 tools/record_gif.py --pid 1234 --which main --seconds 15 --out demo.gif
    --which main   → the largest visible window of the process
    --which popup  → the smallest one (e.g. the heads-up popup)
"""
import argparse
import ctypes
import time
from ctypes import wintypes

from PIL import Image

user32 = ctypes.WinDLL("user32", use_last_error=True)
gdi32 = ctypes.WinDLL("gdi32")
user32.SetProcessDPIAware()

EnumWindowsProc = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)


class BITMAPINFOHEADER(ctypes.Structure):
    _fields_ = [("biSize", wintypes.DWORD), ("biWidth", ctypes.c_long), ("biHeight", ctypes.c_long),
                ("biPlanes", wintypes.WORD), ("biBitCount", wintypes.WORD), ("biCompression", wintypes.DWORD),
                ("biSizeImage", wintypes.DWORD), ("biXPelsPerMeter", ctypes.c_long),
                ("biYPelsPerMeter", ctypes.c_long), ("biClrUsed", wintypes.DWORD), ("biClrImportant", wintypes.DWORD)]


def windows_of(pid):
    found = []

    def cb(hwnd, _):
        p = wintypes.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and user32.IsWindowVisible(hwnd):
            r = wintypes.RECT()
            user32.GetWindowRect(hwnd, ctypes.byref(r))
            w, h = r.right - r.left, r.bottom - r.top
            if w > 50 and h > 50:
                found.append((w * h, hwnd, w, h))
        return True

    user32.EnumWindows(EnumWindowsProc(cb), 0)
    return sorted(found)


def grab(hwnd, w, h):
    hdc = user32.GetWindowDC(hwnd)
    mdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, w, h)
    gdi32.SelectObject(mdc, bmp)
    user32.PrintWindow(hwnd, mdc, 2)
    bi = BITMAPINFOHEADER()
    bi.biSize = ctypes.sizeof(BITMAPINFOHEADER)
    bi.biWidth, bi.biHeight, bi.biPlanes, bi.biBitCount = w, -h, 1, 32
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(mdc, bmp, 0, h, buf, ctypes.byref(bi), 0)
    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(mdc)
    user32.ReleaseDC(hwnd, hdc)
    return Image.frombuffer("RGB", (w, h), buf, "raw", "BGRX", 0, 1)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--pid", type=int, required=True)
    ap.add_argument("--which", choices=["main", "popup"], default="main")
    ap.add_argument("--seconds", type=float, default=10)
    ap.add_argument("--delay", type=float, default=0)
    ap.add_argument("--fps", type=float, default=10)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()

    time.sleep(a.delay)
    frames, stamps = [], []
    end = time.time() + a.seconds
    while time.time() < end:
        t0 = time.time()
        wins = windows_of(a.pid)
        if a.which == "popup":
            wins = [x for x in wins if x[2] < 400]
        if wins:
            _, hwnd, w, h = wins[-1] if a.which == "main" else wins[0]
            img = grab(hwnd, w, h)
            if frames and frames[-1].size != img.size:
                img = img.resize(frames[-1].size)
            frames.append(img)
            stamps.append(t0)
        time.sleep(max(0, 1 / a.fps - (time.time() - t0)))

    if not frames:
        raise SystemExit("no frames captured")

    # merge identical consecutive frames to keep the file small
    out, durations = [frames[0]], []
    last_t = stamps[0]
    for img, t in zip(frames[1:], stamps[1:]):
        if img.tobytes() == out[-1].tobytes():
            continue
        durations.append(int((t - last_t) * 1000))
        out.append(img)
        last_t = t
    durations.append(max(100, int((stamps[-1] - last_t) * 1000)))
    durations[-1] += 1200  # hold the last frame

    pal = [f.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in out]
    pal[0].save(a.out, save_all=True, append_images=pal[1:], duration=durations, loop=0, optimize=True, disposal=1)
    print(f"{a.out}: {len(out)} frames, {sum(durations) / 1000:.1f}s")


if __name__ == "__main__":
    main()
