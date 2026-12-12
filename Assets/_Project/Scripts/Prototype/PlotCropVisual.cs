using UnityEngine;

namespace FarmLand.Empire.Prototype
{
    public sealed class PlotCropVisual : MonoBehaviour
    {
        [SerializeField] private GameObject wheat;
        [SerializeField] private GameObject corn;
        [SerializeField] private GameObject rice;
        [SerializeField] private GameObject readyIndicator;
        [SerializeField] private GameObject orchard;
        private Vector3 indicatorHome;

        private GameObject displayedModel;

        public void Configure(GameObject wheatModel, GameObject cornModel, GameObject riceModel, GameObject indicator, GameObject orchardModel = null)
        {
            wheat = wheatModel;
            corn = cornModel;
            rice = riceModel;
            readyIndicator = indicator;
            orchard = orchardModel;
        }

        private void Awake()
        {
            if (readyIndicator != null) indicatorHome = readyIndicator.transform.localPosition;
        }

        private void LateUpdate()
        {
            if (displayedModel == null) return;
            float time = Time.time;
            displayedModel.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 2f) * 2f);
            if (readyIndicator.activeSelf)
                readyIndicator.transform.localPosition = indicatorHome + Vector3.up * (0.035f * Mathf.Sin(time * 4f));
        }

        public void Show(string crop, float growth)
        {
            GameObject model = crop switch
            {
                "corn" or "sugarcane" or "cotton" => corn,
                "rice" or "potato" or "vegetables" or "soybean" => rice,
                "fruit" => orchard != null ? orchard : rice,
                _ => wheat,
            };
            if (model != displayedModel)
            {
                wheat.SetActive(model == wheat);
                corn.SetActive(model == corn);
                rice.SetActive(model == rice);
                if (orchard != null) orchard.SetActive(model == orchard);
                displayedModel = model;
            }
            model.transform.localScale = new Vector3(1, Mathf.Lerp(0.3f, 1, growth), 1);
            bool ready = growth >= 1;
            if (readyIndicator.activeSelf != ready) readyIndicator.SetActive(ready);
        }
    }
}
