using System;
using Netherlands3D.Twin;
using Netherlands3D.UI.Panels;
using UnityEngine;

namespace Netherlands3D.FirstPersonViewer
{
    public class FirstPersonViewerUIBehaviour : MonoBehaviour
    {
        private FPVHUD fpvhud;
        private void Awake()
        {
            fpvhud = new FPVHUD();
        }

        private void OnEnable()
        {
            App.UIRoot.RegisterHUD(fpvhud);
        }

        private void OnDisable()
        {
            App.UIRoot.UnregisterHUD(fpvhud);
        }
        
        public void DisableFPVUI()
        {
            App.UIRoot.SetHudVisible(fpvhud, false);
        }

        public void EnableFPVUI()
        {
            App.UIRoot.SetHudVisible(fpvhud, true);
        }
    }
}
