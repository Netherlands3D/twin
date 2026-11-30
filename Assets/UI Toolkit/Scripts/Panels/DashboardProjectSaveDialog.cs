using System;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;
using TextField = Netherlands3D.UI.Components.TextField;
using CheckboxToggle = Netherlands3D.UI.Components.CheckboxToggle;

namespace Netherlands3D.UI.Panels
{
    [UxmlElement]
    public partial class DashboardProjectSaveDialog : VisualElement
    {
        public event Action<string> SaveRequested;
        public event Action Cancelled;

        private readonly CheckboxToggle protectProject;
        private readonly VisualElement passwordFields;
        private readonly TextField password;
        private readonly TextField confirmation;
        private readonly Label error;
        private readonly VisualElement overwriteWarning;
        private readonly Button save;
        private readonly Button cancel;
        private bool hasValidationError;
        private bool isSaving;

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
                hasValidationError = false;
                error.AddToClassList(UtilityClassConstants.HIDDEN);
            });
            password.RegisterValueChangedCallback(_ => UpdateValidation());
            confirmation.RegisterValueChangedCallback(_ => UpdateValidation());
            save.clicked += RequestSave;
            cancel.clicked += () => Cancelled?.Invoke();
        }

        public void ShowOverwriteConfirmation(bool show)
        {
            protectProject.EnableInClassList(UtilityClassConstants.HIDDEN, show);
            passwordFields.EnableInClassList(UtilityClassConstants.HIDDEN, show || !protectProject.value);
            overwriteWarning.EnableInClassList(UtilityClassConstants.HIDDEN, !show);
            error.AddToClassList(UtilityClassConstants.HIDDEN);
            save.LabelText = show ? "Vervangen" : "Opslaan";
        }

        public void SetSaving(bool saving)
        {
            isSaving = saving;
            save.SetEnabled(!saving);
            cancel.SetEnabled(!saving);
            protectProject.SetEnabled(!saving);
            passwordFields.SetEnabled(!saving);
        }

        public void ClearPassword()
        {
            password.SetValueWithoutNotify(string.Empty);
            confirmation.SetValueWithoutNotify(string.Empty);
        }

        public void ShowError(string message)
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

        private void RequestSave()
        {
            if (isSaving)
                return;

            hasValidationError = !ValidatePassword();
            if (hasValidationError)
                return;

            SaveRequested?.Invoke(protectProject.value ? password.value : null);
        }
    }
}
