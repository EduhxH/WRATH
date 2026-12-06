using UnityEngine;

namespace Wrath.Gore
{
    /// <summary>
    /// Marca um colisor invisível (paredes invisíveis da arena, bloqueios de janela): o sangue não deixa mancha nele.
    /// Sem isso a mancha ficava "no ar" na frente da cascata, onde fica a parede invisível.
    /// </summary>
    public class NoDecals : MonoBehaviour { }
}
