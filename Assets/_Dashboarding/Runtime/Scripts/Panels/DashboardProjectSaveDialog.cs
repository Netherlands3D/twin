using System;
using System.Runtime.CompilerServices;
using Netherlands3D.Services;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.Services;
using Netherlands3D.Twin.Tools;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;
using TextField = Netherlands3D.UI.Components.TextField;
using CheckboxToggle = Netherlands3D.UI.Components.CheckboxToggle;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardProjectSaveDialog : VisualElement, ISaveDialog
    {
        public VisualElement UIElement => this;
        public UnityEvent<string> SaveRequested { get; } = new();

        private readonly CheckboxToggle protectProject;
        private readonly VisualElement passwordFields;
        private readonly TextField password;
        private readonly TextField confirmation;
        private readonly Label error;
        private readonly VisualElement overwriteWarning;
        private readonly Button save;
        private readonly Button cancel;
        private readonly Tool saveTool;
        private bool hasValidationError;

        public DashboardProjectSaveDialog()
        {
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");

            protectProject = this.Q<CheckboxToggle>("ProtectProject");
            passwordFields = this.Q<VisualElement>("PasswordFields");
            password = this.Q<TextField>("Password");
            confirmation = this.Q<TextField>("ConfirmPassword");
            error = this.Q<Label>("Error");
            overwriteWarning = this.Q<VisualElement>("OverwriteWarning");
            save = this.Q<Button>("Save");
            cancel = this.Q<Button>("Cancel");

            protectProject.RegisterValueChangedCallback(evt =>
            {
                passwordFields.EnableInClassList(UtilityClassConstants.HIDDEN, !evt.newValue);
                ClearPassword();
                error.AddToClassList(UtilityClassConstants.HIDDEN);
            });
            password.RegisterValueChangedCallback(_ => UpdateValidation());
            confirmation.RegisterValueChangedCallback(_ => UpdateValidation());
            save.clicked += RequestSubmitReadOnly;
            save.clicked += RequestSubmitRegular;

            saveTool = ServiceLocator.GetService<ToolService>().GetTool(ToolType.SaveProject);
            saveTool.onClose.AddListener(Hide);
            cancel.clicked += saveTool.Close;
        }

        private void ShowOverwriteConfirmation(bool show)
        {
            protectProject.EnableInClassList(UtilityClassConstants.HIDDEN, show);
            passwordFields.EnableInClassList(UtilityClassConstants.HIDDEN, show || !protectProject.value);
            overwriteWarning.EnableInClassList(UtilityClassConstants.HIDDEN, !show);
            error.AddToClassList(UtilityClassConstants.HIDDEN);
            save.LabelText = show ? "Vervangen" : "Opslaan";
        }

        private void ClearPassword()
        {
            password.SetValueWithoutNotify(string.Empty);
            confirmation.SetValueWithoutNotify(string.Empty);
            hasValidationError = false;
        }

        private void ShowError(string message)
        {
            error.text = message;
            error.RemoveFromClassList(UtilityClassConstants.HIDDEN);
        }

        private bool ValidatePassword()
        {
            if (protectProject.value)
            {
                if (string.IsNullOrWhiteSpace(password.value))
                {
                    ShowError("Vul een wachtwoord in.");
                    return false;
                }

                if (password.value != confirmation.value)
                {
                    ShowError("De wachtwoorden zijn niet gelijk.");
                    return false;
                }
            }

            error.AddToClassList(UtilityClassConstants.HIDDEN);
            return true;
        }

        private void UpdateValidation()
        {
            if (hasValidationError)
                hasValidationError = !ValidatePassword();
        }

        private void RequestSubmitReadOnly()
        {
            if(!protectProject.value)
                return;
            
            hasValidationError = !ValidatePassword();
            if (hasValidationError)
                return;

            var oldReadOnly = ProjectData.Current.ReadOnly;

            ProjectData.Current.ReadOnly = true;
            try
            {
                SaveRequested?.Invoke(password.value);
            }
            catch(Exception e)
            {
                Debug.LogError("Could not save encrypted file: " + e.Message);
                ServiceLocator.GetService<SnackbarService>().DisplayError("Het bestand kon niet worden opgeslagen");
            }

            ProjectData.Current.ReadOnly = oldReadOnly;
        }

        private void RequestSubmitRegular()
        {
            hasValidationError = !ValidatePassword();
            if (hasValidationError)
                return;
            
            try
            {
                SaveRequested?.Invoke(null);
            }
            catch(Exception e)
            {
                Debug.LogError("Could not save file: " + e.Message);
                ServiceLocator.GetService<SnackbarService>().DisplayError("Het bestand kon niet worden opgeslagen");
            }
        }

        public void Show()
        {
            ClearPassword();
            ShowOverwriteConfirmation(false);
            EnableInClassList(UtilityClassConstants.HIDDEN, false);
        }

        public void Hide()
        {
            EnableInClassList(UtilityClassConstants.HIDDEN, true);
        }
    }
}