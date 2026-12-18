#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Metropolis.Foundation
{
    // Local only. AppKit calls the block on the main thread. Return the original
    // event so the Editor and other controls continue to receive normal input.
    internal static class MacGestures
    {
        const string ObjC = "/usr/lib/libobjc.A.dylib";
        const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
        const ulong Scroll = 22, Magnify = 30;
        const ulong Cancelled = 16;

        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(SystemLibrary)] static extern IntPtr dlsym(IntPtr handle, string name);
        [DllImport(ObjC, EntryPoint="objc_msgSend")]
        static extern IntPtr Add(IntPtr type, IntPtr sel, ulong mask, ref Block handler);
        [DllImport(ObjC, EntryPoint="objc_msgSend")]
        static extern void Remove(IntPtr type, IntPtr sel, IntPtr token);
        [DllImport(ObjC, EntryPoint="objc_msgSend")]
        static extern ulong Integer(IntPtr obj, IntPtr sel);
        [DllImport(ObjC, EntryPoint="objc_msgSend")]
        static extern byte Boolean(IntPtr obj, IntPtr sel);
        [DllImport(ObjC, EntryPoint="objc_msgSend")]
        static extern IntPtr ObjectValue(IntPtr obj, IntPtr sel);
        [DllImport(ObjC, EntryPoint="objc_msgSend")]
        static extern double Number(IntPtr obj, IntPtr sel);

        // 64-bit Apple Blocks ABI, no captured variables. AppKit copies the
        // stack block. The descriptor and the managed delegate must outlive it.
        [StructLayout(LayoutKind.Sequential)]
        struct Block
        {
            public IntPtr isa;
            public int flags, reserved;
            public IntPtr invoke, descriptor;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr Handler(IntPtr block, IntPtr evt);
        static readonly Handler callback = Observe;
        static IntPtr eventClass, token, descriptor, remove, type, phase, momentum, precise, dx, dy, magnification;
        static IntPtr window, backingScaleFactor;
        public static float PointScale { get; private set; } = 1f;
        static MapGestures pending;
        static Exception failure;
        public static bool Active => token != IntPtr.Zero;

        public static void Start()
        {
            if (Active) return;
            try
            {
                eventClass = objc_getClass("NSEvent");
                IntPtr isa = dlsym(new IntPtr(-2), "_NSConcreteStackBlock"); // RTLD_DEFAULT
                if (IntPtr.Size != 8 || eventClass == IntPtr.Zero || isa == IntPtr.Zero)
                    throw new PlatformNotSupportedException("AppKit block support unavailable");
                type = sel_registerName("type");
                phase = sel_registerName("phase");
                momentum = sel_registerName("momentumPhase");
                precise = sel_registerName("hasPreciseScrollingDeltas");
                dx = sel_registerName("scrollingDeltaX");
                dy = sel_registerName("scrollingDeltaY");
                magnification = sel_registerName("magnification");
                window = sel_registerName("window");
                backingScaleFactor = sel_registerName("backingScaleFactor");
                remove = sel_registerName("removeMonitor:");
                descriptor = Marshal.AllocHGlobal(2 * IntPtr.Size);
                Marshal.WriteIntPtr(descriptor, IntPtr.Zero);
                Marshal.WriteIntPtr(descriptor, IntPtr.Size, new IntPtr(Marshal.SizeOf<Block>()));
                var block = new Block {
                    isa = isa, descriptor = descriptor,
                    invoke = Marshal.GetFunctionPointerForDelegate(callback)
                };
                token = Add(eventClass, sel_registerName("addLocalMonitorForEventsMatchingMask:handler:"),
                            (1UL << (int)Scroll) | (1UL << (int)Magnify), ref block);
                if (!Active) throw new InvalidOperationException("AppKit declined the event monitor");
#if UNITY_EDITOR_OSX
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Stop;
#endif
            }
            catch (Exception e) { Fallback(e); }
        }

        [AOT.MonoPInvokeCallback(typeof(Handler))]
        static IntPtr Observe(IntPtr block, IntPtr evt)
        {
            try
            {
                ulong kind = Integer(evt,type);
                if (kind == Magnify) pending.Magnify(Number(evt,magnification));
                else if (kind == Scroll)
                {
                    ulong state = Integer(evt,phase), inertia = Integer(evt,momentum);
                    if (((state | inertia) & Cancelled) != 0) { pending = default; return evt; }
                    var target = ObjectValue(evt,window);
                    if (target != IntPtr.Zero)
                        PointScale = (float)Number(target,backingScaleFactor);
                    pending.Scroll(Number(evt,dx),Number(evt,dy),Boolean(evt,precise) != 0,
                                   state != 0,inertia != 0);
                }
            }
            catch (Exception e) { failure = e; }
            return evt;
        }

        public static MapGestures Drain()
        {
            if (failure != null) Fallback(failure);
            var frame = pending;
            pending = default;
            return frame;
        }

        static void Fallback(Exception e)
        {
            Stop();
            Debug.LogWarning("Mac gestures unavailable. Using wheel zoom. " + e.Message);
        }

        public static void Stop()
        {
#if UNITY_EDITOR_OSX
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Stop;
#endif
            if (Active) Remove(eventClass,remove,token);
            token = IntPtr.Zero;
            if (descriptor != IntPtr.Zero) Marshal.FreeHGlobal(descriptor);
            descriptor = IntPtr.Zero;
            pending = default;
            failure = null;
        }
    }
}
#endif
