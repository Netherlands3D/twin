using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    public static class ProjectExportAccess
    {
        public const string RestrictedTooltip = "Niet beschikbaar bij een project dat alleen-lezen is";

        private static bool isAllowed = true;

        public static bool IsAllowed => !Application.isPlaying || isAllowed;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            isAllowed = true;
            Changed = null;
        }

        internal static void SetAllowed(bool allowed)
        {
            if (isAllowed == allowed)
                return;

            isAllowed = allowed;
            Changed?.Invoke();
        }

        public static void BindControl(VisualElement control)
        {
            if (control == null)
                return;

            var originalTooltip = control.tooltip;
            void Update()
            {
                var allowed = control.panel?.contextType != ContextType.Player || IsAllowed;
                control.SetEnabled(allowed);
                control.tooltip = allowed ? originalTooltip : RestrictedTooltip;
            }

            control.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (Application.isPlaying && control.panel?.contextType == ContextType.Player)
                    Changed += Update;
                Update();
            });
            control.RegisterCallback<DetachFromPanelEvent>(_ => Changed -= Update);
            Update();
        }
    }
}
