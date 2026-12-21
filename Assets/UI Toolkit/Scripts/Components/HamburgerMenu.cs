using System.Collections.Generic;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Projects;
using Netherlands3D.UI_Toolkit; //used in preprocessor block
using Netherlands3D.UI.ExtensionMethods;
using UnityEngine;
using UnityEngine.UIElements;

namespace Netherlands3D.UI.Components
{
    [UxmlElement]
    public partial class HamburgerMenu : Foldout
    {
        private const string ExpandedClassName = "is-expanded";
        private const string LastButtonClassName = "is-last";

        private VisualElement HeaderInput => this.Q<VisualElement>(className: "unity-toggle__input");
        private Label HeaderLabel => this.Q<Label>(className: "unity-label");
        private VisualElement Checkmark => this.Q<VisualElement>(className: "unity-foldout__checkmark");
        private VisualElement ButtonGroup => this.Q<VisualElement>("ButtonGroup");

        private Button OpenProjectButton => this.Q<Button>("Open");
        private Button SaveProjectButton => this.Q<Button>("Save");
        private ToolButton SettingsButton => this.Q<ToolButton>("Settings");
        private Button HelpButton => this.Q<Button>("Help");
        private Button ExitButton => this.Q<Button>("Exit");
        
        [UxmlAttribute("text")]
        public string ProjectTitle
        {
            get => text;
            set => text = value;
        }

        [UxmlAttribute("expanded")]
        public bool Expanded
        {
            get => value;
            set => this.value = value;
        }

        public HamburgerMenu()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");

            if (string.IsNullOrEmpty(text))
                text = "Project titel";

            SetValueWithoutNotify(false);

            RegisterCallback<ChangeEvent<bool>>(OnFoldoutValueChanged);
            
            OpenProjectButton.RegisterCallback<ClickEvent>(_ => ServiceLocator.GetService<ToolService>().GetTool(ToolType.OpenProject).Open());
            SaveProjectButton.RegisterCallback<ClickEvent>(_ => ServiceLocator.GetService<ToolService>().GetTool(ToolType.SaveProject).Open());
            SettingsButton.RegisterCallback<ClickEvent>(_ => ServiceLocator.GetService<ToolService>().GetTool(ToolType.Settings).Open());
            HelpButton.RegisterCallback<ClickEvent>(_ => ServiceLocator.GetService<ToolService>().GetTool(ToolType.Help).Open());
            ExitButton.RegisterCallback<ClickEvent>(_ => ServiceLocator.GetService<ApplicationHandler>().PromptExitDialog());

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                MoveButtonGroupIntoContent();
                ReorderHeaderChildren();

                UpdateExpandedClass(value);

                #if UNITY_EDITOR //in the editor we have usually start from the main scene for convenience, but then the ProjectData.Current is not initialized yet. Somehow this exception causes the builds to fail in the pipeline, so we add a frame delay to fix this
                if (ProjectData.Current == null)
                    Debug.LogError("ProjectData.Current is null, this should only happen when starting the app from the main scene. You should not get this error after the ConfigLoader scene.");
                else
                #endif
                    ProjectData.Current.OnDataChanged.AddListener(OnProjectDataChanged);
                // Mark last button (for override border radius)
                schedule.Execute(UpdateLastButtonClass).ExecuteLater(0);
            });
            
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                ProjectData.Current.OnDataChanged.RemoveListener(OnProjectDataChanged);
            });
            
#if !UNITY_EDITOR && UNITY_WEBGL
            ExitButton.EnableInClassList(UtilityClassConstants.HIDDEN, true);
#endif
        }
        

        private void OnProjectDataChanged(ProjectData newProject)
        {
            SaveProjectButton.SetEnabled(!newProject.ReadOnly);
            if (newProject.ReadOnly)
                SaveProjectButton.tooltip = "Dit project staat ingesteld op \"alleen lezen\"";
            else
                SaveProjectButton.tooltip = "Sla het huidige project op";
        }

        public void Open()
        {
            value = true;
        }

        public void Close()
        {
            value = false;
        }

        private void OnFoldoutValueChanged(ChangeEvent<bool> evt)
        {
            if (evt.target != this) return;

            UpdateExpandedClass(evt.newValue);
            schedule.Execute(UpdateLastButtonClass).ExecuteLater(0);
        }

        private void UpdateExpandedClass(bool isExpanded)
        {
            EnableInClassList(ExpandedClassName, isExpanded);
        }

        // Move UXML button group to contentContainer inside the foldout
        private void MoveButtonGroupIntoContent()
        {
            var group = ButtonGroup;
            if (group == null) return;

            if (group.parent == contentContainer) return;

            group.RemoveFromHierarchy();
            contentContainer.Add(group);
        }

        // Move checkmark (hamburger button) and label to the front
        private void ReorderHeaderChildren()
        {
            var input = HeaderInput;
            if (input == null) return;

            var check = Checkmark;
            var label = HeaderLabel;
            if (check == null || label == null) return;

            if (check.parent != input) input.Add(check);
            if (label.parent != input) input.Add(label);

            input.Insert(0, check);
            input.Insert(1, label);
        }

        private void UpdateLastButtonClass()
        {
            var group = ButtonGroup;
            if (group == null) return;

            var buttons = new List<VisualElement>();
            group.Query<VisualElement>(className: "button").ToList(buttons);

            if (buttons.Count == 0) return;

            for (int i = 0; i < buttons.Count; i++)
                buttons[i].RemoveFromClassList(LastButtonClassName);

            buttons[buttons.Count - 1].AddToClassList(LastButtonClassName);
        }
    }
}