using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Dashboarding.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Netherlands3D.Dashboarding.Projects
{
    internal sealed class DashboardProjectSaveController : IDisposable
    {
        private readonly ProjectDataHandler projectDataHandler;
        private readonly Functionality dashboarding;
        private readonly DashboardProjectSaver saver;
        private readonly List<InputAction> suspendedActions = new();
        private DashboardProjectSaveDialog dialog;
        private DashboardProjectSaver.SaveRequest pendingSave;

        public DashboardProjectSaveController(ProjectDataHandler projectDataHandler, string fileNamePrefix, string fileExtension, DashboardBehaviour callbackHost)
        {
            this.projectDataHandler = projectDataHandler;
            dashboarding = DashboardingConfigurator.Dashboarding;
            saver = new DashboardProjectSaver(projectDataHandler, fileNamePrefix, fileExtension, callbackHost);
            projectDataHandler.OnLoadStarted.AddListener(Close);
            dashboarding.OnDisableFunctionality.AddListener(Close);
        }

        public void Show()
        {
            if (dialog != null || !DashboardingConfigurator.IsDashboardingEnabled || !ProjectExportAccess.IsAllowed)
                return;

            dialog = new DashboardProjectSaveDialog();
            dialog.SaveRequested += Save;
            dialog.Cancelled += Close;

            var input = ServiceLocator.GetService<InputService>();
            suspendedActions.AddRange(input.LeftClickAction.actionMap.actions.Where(action => action.enabled));
            foreach (var action in suspendedActions)
                action.Disable();

            App.UIRoot.Root.Add(dialog);
        }

        private void Save(string password)
        {
            try
            {
                if (string.IsNullOrEmpty(password))
                {
                    projectDataHandler.SaveAsFile();
                    Close();
                    return;
                }

                if (pendingSave == null)
                {
                    pendingSave = saver.Prepare();
                    if (pendingSave == null)
                    {
                        Close();
                        return;
                    }

#if UNITY_EDITOR || UNITY_STANDALONE
                    if (pendingSave.FilesExist)
                    {
                        dialog.ShowOverwriteConfirmation(true);
                        return;
                    }
#endif
                }

                dialog.SetSaving(true);
                saver.Save(pendingSave, password);
                dialog.ClearPassword();
                if (!saver.IsDownloading)
                    Close();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Dashboard project save failed ({exception.GetType().Name}).");
                ShowSaveError("Het project kon niet worden opgeslagen. Probeer het opnieuw.");
            }
        }

        public void CompleteDownload(string requestId, bool succeeded)
        {
            if (!saver.CompleteDownload(requestId))
                return;

            if (succeeded)
                Close();
            else
            {
                Debug.LogWarning("Dashboard project downloads could not be started.");
                ShowSaveError("De projectbestanden konden niet worden gedownload. Probeer het opnieuw.");
            }
        }

        private void ShowSaveError(string message)
        {
            saver.CancelDownload();
            pendingSave = null;
            if (dialog == null)
                return;

            dialog.SetSaving(false);
            dialog.ShowOverwriteConfirmation(false);
            dialog.ClearPassword();
            dialog.ShowError(message);
        }

        private void Close()
        {
            if (dialog == null)
                return;

            dialog.SaveRequested -= Save;
            dialog.Cancelled -= Close;
            try
            {
                dialog.ClearPassword();
                dialog.RemoveFromHierarchy();
            }
            finally
            {
                dialog = null;
                pendingSave = null;
                saver.CancelDownload();
                foreach (var action in suspendedActions)
                    action.Enable();
                suspendedActions.Clear();
            }
        }

        public void Dispose()
        {
            projectDataHandler.OnLoadStarted.RemoveListener(Close);
            dashboarding.OnDisableFunctionality.RemoveListener(Close);
            Close();
        }
    }
}
