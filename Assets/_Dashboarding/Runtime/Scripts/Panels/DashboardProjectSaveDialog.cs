using System;
using Netherlands3D.Services;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.Tools;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine.Events;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;
using TextField = Netherlands3D.UI.Components.TextField;
using CheckboxToggle = Netherlands3D.UI.Components.CheckboxToggle;
using Header = Netherlands3D.UI.Components.Header;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardProjectSaveDialog : VisualElement, ISaveDialog
    {
        public enum DialogMode
        {
            Save,
            Open
        }

        public UnityEvent<string> SaveRequested { get; }= new();
        public UnityEvent<string> OpenRequested;

        private readonly Header header;
        private readonly CheckboxToggle protectProject;
        private readonly VisualElement passwordFields;
        private readonly TextField password;
        private readonly TextField confirmation;
        private readonly Label error;
        private readonly VisualElement overwriteWarning;
        private readonly VisualElement confirmationRow;
        private readonly VisualElement saveMessage;
        private readonly VisualElement openMessage;
        private readonly Button save;
        private readonly Button cancel;
        private bool hasValidationError;
        private bool isSaving;
        private DialogMode mode;
        private Tool saveTool;
        
        [UxmlAttribute("dialog-mode")]
        public DialogMode Mode
        {
            get => mode;
            set
            {
                mode = value;
                var opening = mode == DialogMode.Open;
                header.LabelText = opening ? "Project openen" : "Project opslaan";
                header.Image = opening ? "Folder" : "Save";
                save.LabelText = opening ? "Openen" : "Opslaan";
                protectProject.SetValueWithoutNotify(opening);
                protectProject.EnableInClassList(UtilityClassConstants.HIDDEN, opening);
                passwordFields.EnableInClassList(UtilityClassConstants.HIDDEN, !opening);
                confirmationRow.EnableInClassList(UtilityClassConstants.HIDDEN, opening);
                saveMessage.EnableInClassList(UtilityClassConstants.HIDDEN, opening);
                openMessage.EnableInClassList(UtilityClassConstants.HIDDEN, !opening);
                overwriteWarning.AddToClassList(UtilityClassConstants.HIDDEN);
                error.AddToClassList(UtilityClassConstants.HIDDEN);
                hasValidationError = false;
                ClearPassword();
            }
        }

        public DashboardProjectSaveDialog()
        {
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");

            header = this.Q<Header>();
            protectProject = this.Q<CheckboxToggle>("ProtectProject");
            passwordFields = this.Q<VisualElement>("PasswordFields");
            password = this.Q<TextField>("Password");
            confirmation = this.Q<TextField>("ConfirmPassword");
            error = this.Q<Label>("Error");
            overwriteWarning = this.Q<VisualElement>("OverwriteWarning");
            confirmationRow = this.Q<VisualElement>("ConfirmationRow");
            saveMessage = this.Q<VisualElement>("SaveMessage");
            openMessage = this.Q<VisualElement>("OpenMessage");
            save = this.Q<Button>("Save");
            cancel = this.Q<Button>("Cancel");

            protectProject.RegisterValueChangedCallback(evt =>
            {
                passwordFields.EnableInClassList(UtilityClassConstants.HIDDEN, !evt.newValue);
                ClearPassword();
                hasValidationError = false;
                error.AddToClassList(UtilityClassConstants.HIDDEN);
            });
            password.RegisterValueChangedCallback(_ =>
            {
                if (mode == DialogMode.Open)
                    error.AddToClassList(UtilityClassConstants.HIDDEN);
                else
                    UpdateValidation();
            });
            confirmation.RegisterValueChangedCallback(_ => UpdateValidation());
            save.clicked += RequestSubmitReadOnly;
            save.clicked += RequestSubmitRegular;
            Mode = DialogMode.Save;

            SaveRequested = new();
            saveTool = ServiceLocator.GetService<ToolService>().GetTool(ToolType.SaveProject);
            saveTool.onClose.AddListener(Hide);
            cancel.clicked += saveTool.Close;
        }

        public void ShowOverwriteConfirmation(bool show)
        {
            if (mode == DialogMode.Open)
                return;

            protectProject.EnableInClassList(UtilityClassConstants.HIDDEN, show);
            passwordFields.EnableInClassList(UtilityClassConstants.HIDDEN, show || !protectProject.value);
            overwriteWarning.EnableInClassList(UtilityClassConstants.HIDDEN, !show);
            error.AddToClassList(UtilityClassConstants.HIDDEN);
            save.LabelText = show ? "Vervangen" : "Opslaan";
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
            if (mode == DialogMode.Open || protectProject.value)
            {
                if (string.IsNullOrWhiteSpace(password.value))
                {
                    ShowError("Vul een wachtwoord in.");
                    return false;
                }

                if (mode == DialogMode.Save && password.value != confirmation.value)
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

            if (mode == DialogMode.Open)
                OpenRequested?.Invoke(password.value);
            else
            {
                var oldReadOnly = ProjectData.Current.ReadOnly;
                
                ProjectData.Current.ReadOnly = true;
                SaveRequested?.Invoke(password.value);
                ProjectData.Current.ReadOnly = oldReadOnly;
            }
        }
        
        private void RequestSubmitRegular()
        {
            hasValidationError = !ValidatePassword();
            if (hasValidationError)
                return;

            if (mode == DialogMode.Open)
                OpenRequested?.Invoke(password.value);
            else
                SaveRequested?.Invoke(null);
        }

        public void Show()
        {
            EnableInClassList(UtilityClassConstants.HIDDEN, false);
        }

        public void Hide()
        {
            EnableInClassList(UtilityClassConstants.HIDDEN, true);
        }
    }
}