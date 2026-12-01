using Netherlands3D.UI.Components;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine.UIElements;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardHUD : VisualElement
    {
        private readonly VisualElement programOverview;
        private readonly VisualElement phaseProgress;
        private readonly VisualElement phaseChanges;

        public DashboardHUD()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");

            var phaseView = this.Q<ToggleSwitch>("DashboardViewSwitch");
            programOverview = this.Q("ProgramOverviewContent");
            phaseProgress = this.Q("PhaseProgressContent");
            phaseChanges = this.Q("PhaseChangesPanel");

            phaseView.RegisterValueChangedCallback(evt => ShowPhaseView(evt.newValue));
            ShowPhaseView(phaseView.value);
        }

        private void ShowPhaseView(bool showPhaseProgress)
        {
            programOverview.EnableInClassList(UtilityClassConstants.HIDDEN, showPhaseProgress);
            phaseProgress.EnableInClassList(UtilityClassConstants.HIDDEN, !showPhaseProgress);
            phaseChanges.EnableInClassList(UtilityClassConstants.HIDDEN, !showPhaseProgress);
        }
    }
}
