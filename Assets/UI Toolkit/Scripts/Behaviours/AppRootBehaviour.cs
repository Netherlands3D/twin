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

        private HashSet<VisualElement> huds = new();

        private DefaultHUD defaultHud;
        
        //the excuted order of this script should be executed very early to ensure the presence of the approot. 
        private void Awake()
        {
            appDocument = GetComponent<UIDocument>();
            appRoot = appDocument?.rootVisualElement;
            defaultHud = appRoot.Q<DefaultHUD>();
            huds.Add(defaultHud);
        }

        private void Start()
        {
            SetHudVisible(defaultHud, true);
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
            foreach (var hud in huds)
            {
                if(hud == selectedHud)
                    hud.EnableInClassList(UtilityClassConstants.HIDDEN, !visible);
                else
                    hud.EnableInClassList(UtilityClassConstants.HIDDEN, true);
            }
            
            if(!visible)
                appRoot.Q<DefaultHUD>().EnableInClassList(UtilityClassConstants.HIDDEN, false);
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

        public void RegisterHUD(VisualElement hud)
        {
            huds.Add(hud);
            Root.Add(hud);
            hud.EnableInClassList(UtilityClassConstants.HIDDEN, true);
            hud.pickingMode = PickingMode.Ignore;
        }

        public void UnregisterHUD(VisualElement hud)
        {
            huds.Remove(hud);
            Root.Remove(hud);
        }
    }
}
