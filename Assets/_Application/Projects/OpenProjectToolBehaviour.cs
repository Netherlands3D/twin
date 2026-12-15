using Netherlands3D.Services;
using Netherlands3D.Twin.Services;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Netherlands3D.Twin.Projects
{
    [RequireComponent(typeof(ProjectDataHandler))]
    public class OpenProjectToolBehaviour : MonoBehaviour
    {
        private FileOpenService fileOpenService;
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
                    dialog.PasswordSet.RemoveListener(projectDataHandler.SetPassword);
                    projectDataHandler.PasswordAccepted.RemoveListener(dialog.OnPasswordAccepted);
                    App.UIRoot.Root.Remove(dialog.UIElement);
                }
                
                dialog = value;
                App.UIRoot.Root.Add(dialog.UIElement);
                dialog.PasswordSet.AddListener(projectDataHandler.SetPassword);
                projectDataHandler.PasswordAccepted.AddListener(dialog.OnPasswordAccepted);
                dialog.Hide();
            }
        }

        private void Awake()
        {
            fileOpenService = ServiceLocator.GetService<FileOpenService>();
            projectDataHandler = GetComponent<ProjectDataHandler>();
            input = ServiceLocator.GetService<InputService>();
            tools = ServiceLocator.GetService<ToolService>();
        }

        private void OnEnable()
        {
            fileOpenService.onFilesSelected.AddListener(OnFilesSelected);
            projectDataHandler.PasswordRequested.AddListener(OnPasswordRequested);
            projectDataHandler.OnLoadCompleted.AddListener(CloseTool);
            projectDataHandler.OnLoadFailed.AddListener(CloseTool);
            tools.GetTool(ToolType.OpenProject).onOpen.AddListener(LoadProject);
            input.OpenProjectAction.performed += OnLoadActionPerformed;
        }

        private void OnFilesSelected(string files)
        {
            if(string.IsNullOrEmpty(files)) //todo: this should maybe have a separate event
                CloseTool();
        }

        private void CloseTool(ProjectData _)
        {
            CloseTool();
        }

        private void CloseTool()
        {
            projectDataHandler.CancelPasswordRequest();
            tools.GetTool(ToolType.OpenProject).Close();
        }

        private void OnPasswordRequested()
        {
            if (Dialog != null)
            {
                Dialog.Show();
            }
            else
            {
                ServiceLocator.GetService<SnackbarService>().DisplayError("Dit beveiligde project kun je alleen openen in een NL3D-viewer met dashboarding."); //todo: there should be no dashboarding references here
                CloseTool();
            }
        }

        private void OnLoadActionPerformed(InputAction.CallbackContext obj)
        {
            tools.GetTool(ToolType.OpenProject).Open();
        }

        private void OnDisable()
        {
            projectDataHandler.PasswordRequested.RemoveListener(OnPasswordRequested);
            tools.GetTool(ToolType.OpenProject).onOpen.RemoveListener(LoadProject);
            input.OpenProjectAction.performed -= OnLoadActionPerformed;
        }
        
        private void LoadProject()
        {
            fileOpenService.OpenFile("nl3d");
        }
    }
}
