using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit;
using UnityEngine.UIElements;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardProjectOverview : VisualElement
    {
        private const string EmptyValue = "\u2014";

        private readonly Label totalDwellings;
        private readonly Label blockCount;
        private readonly Label nonHousingGrossFloorArea;
        private readonly Label socialShare;
        private readonly Label phaseLabel;
        private readonly Label nonHousingPhaseLabel;

        public DashboardProjectOverview()
        {
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");

            totalDwellings = this.Q<Label>("ProjectDwellings");
            blockCount = this.Q<Label>("ProjectBlocks");
            nonHousingGrossFloorArea = this.Q<Label>("ProjectNonHousingGrossFloorArea");
            socialShare = this.Q<Label>("ProjectSocialShare");
            phaseLabel = this.Q<Label>("ProjectPhase");
            nonHousingPhaseLabel = this.Q<Label>("ProjectNonHousingPhase");
        }

        internal void SetData(string dwellings, string blocks, string grossFloorArea, string share)
        {
            SetData(dwellings, blocks, grossFloorArea, share, null);
        }

        internal void SetData(string dwellings, string blocks, string grossFloorArea, string share, string phase)
        {
            totalDwellings.text = DisplayValue(dwellings);
            blockCount.text = DisplayValue(blocks);
            nonHousingGrossFloorArea.text = DisplayValue(grossFloorArea);
            socialShare.text = DisplayValue(share);
            var context = phase == null ? "Laatste beschikbare gegevens" : $"Planfase {phase}";
            phaseLabel.text = context;
            nonHousingPhaseLabel.text = context;
        }

        internal void SetProgram(bool nonHousing)
        {
            totalDwellings.parent.EnableInClassList(UtilityClassConstants.HIDDEN, nonHousing);
            socialShare.parent.EnableInClassList(UtilityClassConstants.HIDDEN, nonHousing);
            nonHousingGrossFloorArea.parent.EnableInClassList(UtilityClassConstants.HIDDEN, !nonHousing);
        }

        private static string DisplayValue(string value) => string.IsNullOrWhiteSpace(value) ? EmptyValue : value;
    }
}
