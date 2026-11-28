using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Project._root.Scripts.ArtMesh.ArtDetails.Runtime
{
    /// <summary>
    /// Привязка детали к месту на меше ArtForms: треугольник и барицентрические координаты. Точка привязки
    /// следует за деформацией меша. basePosition (позиция в базовой форме) позволяет перепривязать деталь
    /// после перепекания меша.
    /// </summary>
    [Serializable]
    public sealed class ArtDetailBinding
    {
        [FormerlySerializedAs("isBound")]
        public bool IsBound;

        [FormerlySerializedAs("triangle")]
        public int Triangle;                     // индекс треугольника (в списке треугольников сабмеша 0)

        [FormerlySerializedAs("barycentric")]
        public Vector3 Barycentric = new Vector3(1f, 0f, 0f);

        [FormerlySerializedAs("basePosition")]
        public Vector2 BasePosition;             // точка привязки в базовой форме меша

        [FormerlySerializedAs("vertexCount")]
        public int VertexCount;                  // число вершин меша на момент привязки (проверка актуальности)
    }
}
