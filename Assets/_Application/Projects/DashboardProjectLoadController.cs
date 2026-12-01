using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICSharpCode.SharpZipLib.Zip;
using Netherlands3D.Services;
using Netherlands3D.Twin.Configuration;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Services;
using Netherlands3D.UI.Panels;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Netherlands3D.Twin.Projects
{
    internal sealed class DashboardProjectLoadController : IDisposable
    {
        private readonly ProjectDataHandler projectDataHandler;
        private readonly string projectFileName;
        private readonly Functionality dashboarding;
        private readonly List<InputAction> suspendedActions = new();
        private DashboardProjectSaveDialog dialog;
        private string filePath;

        public DashboardProjectLoadController(ProjectDataHandler projectDataHandler, string projectFileName)
        {
            this.projectDataHandler = projectDataHandler;
            this.projectFileName = projectFileName;
            dashboarding = Configurator.Dashboarding;
            projectDataHandler.OnLoadStarted.AddListener(Close);
            dashboarding.OnDisableFunctionality.AddListener(Cancel);
        }

        public void Show(string path)
        {
            if (dialog != null || !Configurator.IsDashboardingEnabled)
                return;

            filePath = path;
            dialog = new DashboardProjectSaveDialog { Mode = DashboardProjectSaveDialog.DialogMode.Open };
            dialog.OpenRequested += Open;
            dialog.Cancelled += Cancel;

            var input = ServiceLocator.GetService<InputService>();
            suspendedActions.AddRange(input.LeftClickAction.actionMap.actions.Where(action => action.enabled));
            foreach (var action in suspendedActions)
                action.Disable();

            ServiceLocator.GetService<DialogService>().AddOverlay(dialog);
        }

        private void Open(string password)
        {
            dialog.SetSaving(true);
            ZipFile archive;
            try
            {
                archive = DashboardProjectLoader.OpenValidatedArchive(filePath, password, projectFileName);
            }
            catch (Exception exception) when (exception is ZipException or JsonException or InvalidDataException)
            {
                ShowError("Het wachtwoord is onjuist of het projectbestand is beschadigd.");
                return;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Protected project validation failed ({exception.GetType().Name}).");
                ShowError("Dit projectbestand kan niet worden gelezen. Probeer het opnieuw.");
                return;
            }

            using (archive)
            {
                try
                {
                    if (!Configurator.IsDashboardingEnabled)
                    {
                        Cancel();
                        return;
                    }

                    Close();
                    ProjectExportAccess.SetAllowed(false);
                    projectDataHandler.LoadProjectArchive(archive);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"Protected project loading failed ({exception.GetType().Name}).");
                    App.Snackbar.DisplayError("Het project kon niet volledig worden geladen.");
                    projectDataHandler.OnLoadFailed.Invoke();
                }
                finally
                {
                    archive.Password = null;
                }
            }
        }

        private void ShowError(string message)
        {
            dialog.ClearPassword();
            dialog.SetSaving(false);
            dialog.ShowError(message);
        }

        public void Cancel()
        {
            if (dialog == null)
                return;

            Close();
            projectDataHandler.OnLoadFailed.Invoke();
        }

        private void Close()
        {
            if (dialog == null)
                return;

            dialog.OpenRequested -= Open;
            dialog.Cancelled -= Cancel;
            try
            {
                dialog.ClearPassword();
                dialog.RemoveFromHierarchy();
            }
            finally
            {
                dialog = null;
                filePath = null;
                foreach (var action in suspendedActions)
                    action.Enable();
                suspendedActions.Clear();
            }
        }

        public void Dispose()
        {
            projectDataHandler.OnLoadStarted.RemoveListener(Close);
            dashboarding.OnDisableFunctionality.RemoveListener(Cancel);
            Close();
        }
    }
}
