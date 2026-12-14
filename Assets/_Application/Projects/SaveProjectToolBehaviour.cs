using System;
using Netherlands3D.Services;
using Netherlands3D.Twin.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    [RequireComponent(typeof(ProjectDataHandler))]
    public class SaveProjectToolBehaviour : MonoBehaviour
    {
        private InputService input;
        private ToolService tools;
        private ProjectDataHandler projectDataHandler;
        private ISaveDialog dialog;

        public ISaveDialog Dialog
        {
            get => dialog;
            set
            {
                if(dialog != null)
                {
                    dialog.SaveRequested.RemoveListener(SaveProject);
                    App.UIRoot.Root.Remove(dialog as VisualElement);
                }
                
                dialog = value;
                App.UIRoot.Root.Add(dialog as VisualElement);
                dialog.SaveRequested.AddListener(SaveProject);
                dialog.Hide();
            }
        }

        private void Awake()
        {
            projectDataHandler = GetComponent<ProjectDataHandler>();
            input = ServiceLocator.GetService<InputService>();
            tools = ServiceLocator.GetService<ToolService>();
        }

        private void OnEnable()
        {
            tools.GetTool(ToolType.SaveProject).onOpen.AddListener(HandleSaveAction);
            input.SaveProjectAction.performed += OnSaveActionPerformed;
        }

        private void OnSaveActionPerformed(InputAction.CallbackContext obj)
        {
            tools.GetTool(ToolType.SaveProject).Open();
        }

        private void OnDisable()
        {
            tools.GetTool(ToolType.SaveProject).onOpen.RemoveListener(HandleSaveAction);
            input.SaveProjectAction.performed -= OnSaveActionPerformed;
        }

        private void HandleSaveAction()
        {
            if(ProjectData.Current.ReadOnly)
            {
                ServiceLocator.GetService<SnackbarService>().DisplayMessage("Dit project staat ingesteld op \"alleen lezen\"");
                tools.GetTool(ToolType.SaveProject).Close();
                return;
            }
            
            if (Dialog != null)
                Dialog.Show();
            else
                SaveProject(null);
        }

        private void SaveProject(string password)
        {
            projectDataHandler.SaveAsFile(password);
            var tools = ServiceLocator.GetService<ToolService>();
            tools.GetTool(ToolType.SaveProject).Close();
        }
    }
}
