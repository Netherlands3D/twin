using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    public static class ProjectExportAccess
    {
        internal const string RestrictedTooltip = "Niet beschikbaar bij een beveiligd project";

        public static bool IsAllowed { get; private set; } = true;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            IsAllowed = true;
            Changed = null;
        }

        internal static void SetAllowed(bool allowed)
        {
            if (IsAllowed == allowed)
                return;

            IsAllowed = allowed;
            Changed?.Invoke();
        }

        public static void BindControl(VisualElement control)
        {
            var originalTooltip = control.tooltip;
            void Update()
            {
                control.SetEnabled(IsAllowed);
                control.tooltip = IsAllowed ? originalTooltip : RestrictedTooltip;
            }

            control.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                Changed += Update;
                Update();
            });
            control.RegisterCallback<DetachFromPanelEvent>(_ => Changed -= Update);
            Update();
        }
    }
}
