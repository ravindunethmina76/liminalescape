using System.Collections.Generic;
using UnityEngine;

namespace LiminalEscape
{
    public sealed class RoomLightSwitch : MonoBehaviour
    {
        public bool isOn;
        public Transform togglePaddle;
        public Renderer indicatorRenderer;
        public Light indicatorLight;
        public Material onPanelMaterial;
        public Material offPanelMaterial;

        readonly List<Light> roomLights = new List<Light>();
        readonly List<Renderer> roomPanels = new List<Renderer>();
        readonly List<FlickeringLight> flickers = new List<FlickeringLight>();

        static Material indicatorOffMat, indicatorOnMat;

        public void Configure(
            List<Light> lights,
            List<Renderer> panels,
            List<FlickeringLight> flickerComponents,
            Material onPanelMat,
            Material offPanelMat,
            bool startOn)
        {
            roomLights.Clear();
            if (lights != null) roomLights.AddRange(lights);
            roomPanels.Clear();
            if (panels != null) roomPanels.AddRange(panels);
            flickers.Clear();
            if (flickerComponents != null) flickers.AddRange(flickerComponents);
            onPanelMaterial = onPanelMat;
            offPanelMaterial = offPanelMat;
            isOn = startOn;
            ApplyState();
        }

        public void Toggle()
        {
            isOn = !isOn;
            ApplyState();
        }

        void ApplyState()
        {
            for (int i = 0; i < roomLights.Count; i++)
            {
                if (roomLights[i]) roomLights[i].enabled = isOn;
            }
            for (int i = 0; i < flickers.Count; i++)
            {
                if (flickers[i]) flickers[i].enabled = isOn;
            }
            for (int i = 0; i < roomPanels.Count; i++)
            {
                if (!roomPanels[i]) continue;
                roomPanels[i].sharedMaterial = isOn ? onPanelMaterial : offPanelMaterial;
            }

            if (togglePaddle)
                togglePaddle.localRotation = Quaternion.Euler(isOn ? -28f : 28f, 0f, 0f);

            if (!indicatorOffMat)
            {
                indicatorOffMat = new Material(Shader.Find("Standard"));
                indicatorOffMat.color = new Color(.75f, .08f, .06f);
                indicatorOffMat.EnableKeyword("_EMISSION");
                indicatorOffMat.SetColor("_EmissionColor", new Color(.55f, .05f, .04f));
            }
            if (!indicatorOnMat)
            {
                indicatorOnMat = new Material(Shader.Find("Standard"));
                indicatorOnMat.color = new Color(.25f, .85f, .35f);
                indicatorOnMat.EnableKeyword("_EMISSION");
                indicatorOnMat.SetColor("_EmissionColor", new Color(.15f, .55f, .2f));
            }

            if (indicatorRenderer)
                indicatorRenderer.sharedMaterial = isOn ? indicatorOnMat : indicatorOffMat;

            if (indicatorLight)
                indicatorLight.color = isOn ? new Color(.35f, .9f, .45f) : new Color(.9f, .14f, .1f);
        }

        void Update()
        {
            if (!isOn || !GameState.Instance || GameState.Instance.health <= 0f) return;
        }
    }
}
