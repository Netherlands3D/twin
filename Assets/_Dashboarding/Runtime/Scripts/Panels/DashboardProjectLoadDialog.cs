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

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardProjectLoadDialog : VisualElement, ILoadDialog
    {
        public VisualElement UIElement => this;
        public UnityEvent<string> PasswordSet { get; } = new();

        private readonly TextField password;
        private readonly Label error;
        private readonly Button open;
        private readonly Button cancel;
        private readonly Tool loadTool;

        public DashboardProjectLoadDialog()
        {
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");

            password = this.Q<TextField>("Password");
            error = this.Q<Label>("Error");
            open = this.Q<Button>("Open");
            cancel = this.Q<Button>("Cancel");

            password.RegisterValueChangedCallback(_ => error.AddToClassList(UtilityClassConstants.HIDDEN));
            open.clicked += RequestSubmit;

            loadTool = ServiceLocator.GetService<ToolService>().GetTool(ToolType.OpenProject);
            loadTool.onClose.AddListener(Hide);
            cancel.clicked += loadTool.Close;
        }

        private void ClearPassword()
        {
            password.SetValueWithoutNotify(string.Empty);
            error.AddToClassList(UtilityClassConstants.HIDDEN);
        }

        private void ShowError(string message)
        {
            error.text = message;
            error.RemoveFromClassList(UtilityClassConstants.HIDDEN);
        }

        private void RequestSubmit()
        {
            if (string.IsNullOrWhiteSpace(password.value))
            {
                ShowError("Vul een wachtwoord in.");
                return;
            }

            error.AddToClassList(UtilityClassConstants.HIDDEN);
            PasswordSet?.Invoke(password.value);
        }

        public void Show()
        {
            ClearPassword();
            EnableInClassList(UtilityClassConstants.HIDDEN, false);
        }

        public void Hide()
        {
            EnableInClassList(UtilityClassConstants.HIDDEN, true);
        }

        public void OnPasswordAccepted(bool accepted)
        {
            if (accepted)
                Hide();
            else
                ShowError("Het wachtwoord is onjuist of het projectbestand is beschadigd.");
        }
    }
}