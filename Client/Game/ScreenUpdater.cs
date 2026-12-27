using System;
using UnityEngine;

namespace MoreCheckmarks.Game
{
    /// <summary>
    /// Brings what is on screen up to date, once per frame at most. In LateUpdate, so that it comes after the
    /// tracker has done its work for the frame.
    /// </summary>
    internal sealed class ScreenUpdater : MonoBehaviour
    {
        /// <summary>Settings may change on another thread, so the event only leaves this note.</summary>
        private static volatile bool _due;

        public ScreenUpdater(IntPtr pointer) : base(pointer)
        {
        }

        public static void Install()
        {
            Tracker.Updated += RedrawSoon;
        }

        public static void RedrawSoon() => _due = true;

        public void LateUpdate()
        {
            try
            {
                if (VisibleMarks.Any && Wishlist.HasChanged()) _due = true;
                if (_due)
                {
                    _due = false;
                    VisibleMarks.Refresh();
                    OpenTooltip.Refresh();
                }
                else
                {
                    OpenTooltip.FollowKey();
                }
            }
            catch (Exception e)
            {
                Tracker.LogOnce("Could not update the screen", e);
            }
        }
    }
}
