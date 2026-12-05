using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const float HexAxisSeconds = .46f;
        private static readonly Color HexGold = new Color(1,.72f,.23f);
        private static readonly Color HexMint = new Color(.18f,.75f,.65f);
        private readonly MeshRenderer[] hexIndexes = new MeshRenderer[AdventurerStats.Count];
        private MaterialPropertyBlock darkHexIndex;
        private MeshRenderer hexButton;
        private Mesh idlePinMesh;
        private MeshRenderer idlePins;
        private Vector3 hexButtonRest;
        private bool hexScanHeld;
        private float hexScanProgress;
        private AdventurerStats hexScanStats;

        private void BuildIdlePinMesh()
        {
            // All sixty unlit pins share one material and never move. Keep their
            // individual renderers available for the held scan and its reading labels.
            var parts = new CombineInstance[dialPins.Length];
            int i = 0;
            foreach (MeshRenderer pin in dialPins)
            {
                parts[i++] = new CombineInstance {
                    mesh = pin.GetComponent<MeshFilter>().sharedMesh,
                    transform = surveyHex.worldToLocalMatrix * pin.localToWorldMatrix
                };
            }
            idlePinMesh = new Mesh { name = "Погашенные деления шестигранника" };
            idlePinMesh.CombineMeshes(parts);
            idlePinMesh.UploadMeshData(true);
            var group = new GameObject(idlePinMesh.name);
            group.transform.SetParent(surveyHex, false);
            group.AddComponent<MeshFilter>().sharedMesh = idlePinMesh;
            idlePins = group.AddComponent<MeshRenderer>();
            var source = dialPins[0, 0];
            group.layer = source.gameObject.layer;
            idlePins.sharedMaterial = source.sharedMaterial;
            idlePins.shadowCastingMode = source.shadowCastingMode;
            idlePins.receiveShadows = source.receiveShadows;
            ShowScanPins(false);
        }

        private void ShowScanPins(bool scanning)
        {
            idlePins.enabled = !scanning;
            foreach (MeshRenderer pin in dialPins) pin.enabled = scanning;
        }

        private string HexScanCaption => !hexScanHeld ? "Зажмите ЛКМ на центральной кнопке"
            : hexScanProgress < AdventurerStats.Count ? "Снимаем показания…"
            : "Светлая точка отмечает последнее деление";

        private void HandleHexPointer()
        {
            Event input=Event.current;
            if (input.button!=0) return;
            if (input.rawType==EventType.MouseUp && hexScanHeld)
            {
                StopHexScan();
                input.Use();
            }
            else if (input.type==EventType.MouseDown && !hexScanHeld && IsOnHexButton(paperPointer))
            {
                StartHexScan();
                input.Use();
            }
        }

        private bool IsOnHexButton(Vector2 pointer)
        {
            Bounds button=hexButton.bounds;
            Ray ray=view.ViewportPointToRay(PointerViewport(pointer));
            var surface=new Plane(surveyHex.up,button.center);
            float radius=button.extents.x+.007f;
            return surface.Raycast(ray,out float distance)
                && (ray.GetPoint(distance)-button.center).sqrMagnitude<=radius*radius;
        }

        private void StartHexScan()
        {
            hexScanStats=PartyStats(visitors[activeVisitor]);
            hexScanHeld=true;
            hexAudio.Play();
            ShowScanPins(true);
            hexButton.transform.position-=surveyHex.up*.0028f;
        }

        private void UpdateHexScan(float elapsed)
        {
            if (Input.GetMouseButtonUp(0)) StopHexScan();
            if (hexScanHeld) AdvanceHexScan(elapsed);
        }

        private void AdvanceHexScan(float elapsed)
        {
            const int axes=AdventurerStats.Count;
            if (hexScanProgress>=axes) return;
            float previous=hexScanProgress;
            hexScanProgress=Mathf.Min(axes,previous+elapsed/HexAxisSeconds);
            if (hexScanProgress < axes && Mathf.FloorToInt(previous) != Mathf.FloorToInt(hexScanProgress))
                hexAudio.Play();
            for(int axis=0;axis<axes;axis++)
            {
                int value=hexScanStats.Value(axis);
                int before=Mathf.FloorToInt(Mathf.Clamp01(previous-axis)*value);
                int after=Mathf.FloorToInt(Mathf.Clamp01(hexScanProgress-axis)*value);
                for(int pin=before;pin<after;pin++)
                    LightHexSignal(dialPins[axis,pin],pin==value-1 ? HexGold : HexMint);
                if(previous<axis+1 && hexScanProgress>=axis+1)
                    LightHexSignal(hexIndexes[axis],HexMint);
            }
            if (hexScanProgress==axes && TakingApplication) intake.hexRead=true;
        }

        private void LightHexSignal(MeshRenderer signal,Color color)
        {
            pinTint.SetColor("_Color",color);
            pinTint.SetColor("_EmissionColor",color*.7f);
            signal.SetPropertyBlock(pinTint);
        }

        private void StopHexScan()
        {
            if (!hexScanHeld) return;
            hexScanHeld=false;
            hexAudio.Stop();
            hexScanProgress=0;
            hexButton.transform.localPosition=hexButtonRest;
            foreach (MeshRenderer pin in dialPins) pin.SetPropertyBlock(null);
            foreach (MeshRenderer index in hexIndexes) index.SetPropertyBlock(darkHexIndex);
            ShowScanPins(false);
        }
    }
}
