using System.Collections.Generic;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI.Panels;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Netherlands3D
{
    [RequireComponent(typeof(UIDocument))]
    public class AppRootBehaviour : MonoBehaviour
    {
        public VisualElement Root => appRoot;

        private UIDocument appDocument;
        private VisualElement appRoot;
        private readonly HashSet<VisualElement> huds = new();
        private DefaultHUD defaultHud;
        private FPVHUD fpvHud;

        public enum Hud
        {
            None,
            DefaultHUD,
            FPVHUD
        }

        //the excuted order of this script should be executed very early to ensure the presence of the approot. 
        private void Awake()
        {
            appDocument = GetComponent<UIDocument>();
            appRoot = appDocument?.rootVisualElement;
            defaultHud = appRoot.Q<DefaultHUD>();
            fpvHud = appRoot.Q<FPVHUD>();
            huds.Add(defaultHud);
            huds.Add(fpvHud);
        }

        private void Start()
        {
            SetHudVisible(defaultHud, true);
        }

        public void SwitchToHud(Hud hud)
        {
            VisualElement selected = hud switch
            {
                Hud.FPVHUD => fpvHud,
                _ => defaultHud
            };
            SetHudVisible(selected, hud != Hud.None);
        }

        //todo: in the future we might want to create a list of huds we can switch between, so we avoid multiple true/false permutations, but for now we only have 2, so this is not needed yet
        public void DisableFPVUI()
        {
            SwitchToHud(Hud.DefaultHUD);
        }

        public void EnableFPVUI()
        {
            SwitchToHud(Hud.FPVHUD);
        }

        /// <summary>
        /// Some UI elements should behave differently (i.e. be shown) when a functionality is enabled. This code
        /// will add a class on the top-most level so that each component can decide how to respond when a functionality
        /// is enabled.
        /// </summary>
        public void EnableFunctionality(Functionality functionality)
        {
            appRoot.AddToClassList("app--functionality-" + functionality.Id);
        }

        /// <summary>
        /// Removes the global class that allows part of the application's UI to respond to the functionality being
        /// disabled.
        /// </summary>
        public void DisableFunctionality(Functionality functionality)
        {
            appRoot.RemoveFromClassList("app--functionality-" + functionality.Id);
        }

        public void SetHudVisible(VisualElement selectedHud, bool visible)
        {
            var visibleHud = visible ? selectedHud : defaultHud;
            foreach (var hud in huds)
                hud.EnableInClassList(UtilityClassConstants.HIDDEN, hud != visibleHud);
        }

        public void RegisterHUD(VisualElement hud)
        {
            if (hud == null || !huds.Add(hud))
                return;

            if (hud.parent != Root)
                Root.Add(hud);
            hud.AddToClassList(UtilityClassConstants.HIDDEN);
            hud.pickingMode = PickingMode.Ignore;
        }

        public void UnregisterHUD(VisualElement hud)
        {
            if (hud == null || !huds.Remove(hud))
                return;

            hud.RemoveFromHierarchy();
        }

        public Vector2 GetPanelClickPosition()
        {
            var screenPos = Pointer.current.position.ReadValue();
            screenPos.y = Screen.height - screenPos.y;
            return RuntimePanelUtils.ScreenToPanel(appRoot.panel, screenPos);
        }

        public Vector2 GetUIPositionFromScreenPosition(Vector2 screenPos)
        {
            screenPos.y = Screen.height - screenPos.y;
            return RuntimePanelUtils.ScreenToPanel(appRoot.panel, screenPos);
        }

        public bool IsPointerOverUI()
        {
            return IsPointerOverUI(out _);
        }
        
        public bool IsPointerOverUI(out VisualElement picked)
        {
            Vector2 panelPosition = GetPanelClickPosition();
            picked = appRoot.panel.Pick(panelPosition);
            return picked != null;
        }
    }
}
