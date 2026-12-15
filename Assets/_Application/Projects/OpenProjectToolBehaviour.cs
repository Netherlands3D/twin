using System;
using Netherlands3D.Services;
using Netherlands3D.Twin.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    [RequireComponent(typeof(ProjectDataHandler))]
    public class OpenProjectToolBehaviour : MonoBehaviour
    {
        private InputService input;
        private ToolService tools;
        private ProjectDataHandler projectDataHandler;
        private ILoadDialog dialog;

        public ILoadDialog Dialog
        {
            get => dialog;
            set
            {
                if(dialog != null)
                {
                    dialog.LoadRequested.RemoveListener(LoadProjectWithPassword);
                    App.UIRoot.Root.Remove(dialog.UIElement);
                }
                
                dialog = value;
                App.UIRoot.Root.Add(dialog.UIElement);
                dialog.LoadRequested.AddListener(LoadProjectWithPassword);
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
            tools.GetTool(ToolType.OpenProject).onOpen.AddListener(HandleLoadAction);
            input.OpenProjectAction.performed += OnLoadActionPerformed;
        }

        private void OnLoadActionPerformed(InputAction.CallbackContext obj)
        {
            tools.GetTool(ToolType.OpenProject).Open();
        }

        private void OnDisable()
        {
            tools.GetTool(ToolType.OpenProject).onOpen.RemoveListener(HandleLoadAction);
            input.OpenProjectAction.performed -= OnLoadActionPerformed;
        }

        private void HandleLoadAction()
        {
            if (Dialog != null)
                Dialog.Show();
            else
                LoadProject();
        }

        private void LoadProject()
        {
            FileOpenService fileOpenService = ServiceLocator.GetService<FileOpenService>();
            fileOpenService.OpenFile("nl3d");
            tools.GetTool(ToolType.OpenProject).Close();
        }

        private void LoadProjectWithPassword(string password)
        {
            Debug.LogError("pw not implemented");
        }
    }
}
