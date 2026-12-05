using UnityEngine;
using Wrath.Player;

namespace Wrath.Weapons
{
    /// <summary>
    /// Base das armas em primeira pessoa. Cada arma vive como filha do "Viewmodel" da câmera.
    /// Se nenhum modelo for atribuído, a arma gera um placeholder com primitivas (trocar depois
    /// pelos modelos do time ou pelos .mdl do LibreQuake).
    /// </summary>
    public abstract class Weapon : MonoBehaviour
    {
        public string weaponId = "weapon";
        public string displayName = "WEAPON";

        [Tooltip("Modelo do viewmodel (opcional). Se vazio, um placeholder é gerado em runtime.")]
        public Transform model;
        public Vector3 holdPosition = new Vector3(0.3f, -0.32f, 0.55f);
        public Vector3 holdEuler = Vector3.zero;

        protected WrathPlayer player;
        protected Transform pivot;   // nó animado (coice, swing...)

        public bool IsEquipped { get; private set; }
        public virtual bool CanSwitchOut => true;
        /// <summary>Nó animado do viewmodel (quem pilota a arma de fora, como o SotCSwordController do Ato 4, mexe nele).</summary>
        public Transform Pivot => pivot;

        public void Initialize(WrathPlayer owner)
        {
            player = owner;
            pivot = transform.Find("Pivot");
            if (pivot == null)
            {
                pivot = new GameObject("Pivot").transform;
                pivot.SetParent(transform, false);
            }
            pivot.localPosition = holdPosition;
            pivot.localRotation = Quaternion.Euler(holdEuler);

            if (model == null) model = BuildPlaceholder(pivot);
            else if (model.parent != pivot) model.SetParent(pivot, false);

            foreach (var c in GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            OnInitialized();
            gameObject.SetActive(false);
        }

        protected virtual void OnInitialized() { }

        /// <summary>Cria o modelo placeholder (primitivas). Deve devolver a raiz criada.</summary>
        protected abstract Transform BuildPlaceholder(Transform parent);

        public virtual void OnEquip()
        {
            IsEquipped = true;
            gameObject.SetActive(true);
        }

        public virtual void OnUnequip()
        {
            IsEquipped = false;
            gameObject.SetActive(false);
        }

        /// <summary>Chamado todo frame enquanto a arma está equipada (lê o input e age).</summary>
        public abstract void Tick();

        // ---------------- Helpers para montar placeholders ----------------

        protected static Transform Part(Transform parent, PrimitiveType type, string material, Vector3 pos, Vector3 euler, Vector3 scale, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name ?? type.ToString();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Core.WrathMaterials.Get(material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        protected static Transform Empty(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }
    }
}
