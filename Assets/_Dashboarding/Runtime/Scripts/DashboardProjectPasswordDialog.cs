using System;
using System.Linq;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;
using Header = Netherlands3D.UI.Components.Header;
using TextField = Netherlands3D.UI.Components.TextField;

namespace Netherlands3D.Dashboarding.UI
{
    internal sealed class DashboardProjectPasswordDialog : VisualElement
    {
        private readonly TextField password = new() { Password = true };
        private readonly Label error = new();
        private readonly InputAction[] suspendedActions;

        internal DashboardProjectPasswordDialog(Action<string> open, Action cancel)
        {
            style.position = Position.Absolute;
            style.top = style.right = style.bottom = style.left = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.backgroundColor = new Color(0, 0, 0, 0.4f);

            var panel = new VisualElement();
            panel.style.width = 440;
            panel.style.maxWidth = Length.Percent(95);
            panel.style.paddingTop = panel.style.paddingRight = panel.style.paddingBottom = panel.style.paddingLeft = 20;
            panel.style.borderTopLeftRadius = panel.style.borderTopRightRadius =
                panel.style.borderBottomRightRadius = panel.style.borderBottomLeftRadius = 8;
            panel.style.backgroundColor = Color.white;
            panel.style.color = (Color)new Color32(32, 45, 59, 255);
            panel.Add(new Header { LabelText = "Project openen", Image = "Folder" });
            panel.Add(new Label("Vul het wachtwoord in om dit beveiligde dashboardproject te openen.")
                { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 12 } });
            panel.Add(new Label("Wachtwoord"));
            panel.Add(password);
            error.style.whiteSpace = WhiteSpace.Normal;
            error.style.color = (Color)new Color32(155, 37, 31, 255);
            error.style.display = DisplayStyle.None;
            panel.Add(error);

            void Submit()
            {
                var value = password.value;
                if (string.IsNullOrEmpty(value))
                {
                    ShowError("Vul een wachtwoord in.");
                    return;
                }

                password.SetValueWithoutNotify(string.Empty);
                open(value);
            }

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.FlexEnd;
            buttons.style.marginTop = 12;
            var cancelButton = new Button { LabelText = "Annuleren", ShowIcon = Button.ButtonStyle.Normal };
            cancelButton.style.marginRight = 8;
            cancelButton.clicked += cancel;
            var openButton = new Button { LabelText = "Openen", ShowIcon = Button.ButtonStyle.Normal };
            openButton.clicked += Submit;
            buttons.Add(cancelButton);
            buttons.Add(openButton);
            panel.Add(buttons);
            Add(panel);

            password.RegisterValueChangedCallback(_ => error.style.display = DisplayStyle.None);
            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape)
                    cancel();
                else if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                    Submit();
                else
                    return;
                evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);

            var input = ServiceLocator.GetService<InputService>();
            suspendedActions = input.LeftClickAction.actionMap.actions.Where(action => action.enabled).ToArray();
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                foreach (var action in suspendedActions)
                    action.Disable();
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                password.SetValueWithoutNotify(string.Empty);
                foreach (var action in suspendedActions)
                    action.Enable();
            });
        }

        internal void FocusPassword() => password.Focus();

        internal void ShowError(string message)
        {
            error.text = message;
            error.style.display = DisplayStyle.Flex;
            FocusPassword();
        }
    }
}
