using System;
using UnityEngine;

namespace _root.Scripts.ArtMesh.Runtime.ArtForms
{
    /// <summary>
    /// Живая текстура вершин. В игре её нет: ключи уходят в блок свойств из рантайма.
    /// Редактор подставляет свою реализацию.
    /// </summary>
    public interface IFormVertexEdit : IDisposable
    {
        int Stamp(ArtFormsState state, Vector3[] lattice, bool hasLattice);

        void Apply(MaterialPropertyBlock block, int vertexCount);
    }

    public interface IFormVertexEditFactory
    {
        IFormVertexEdit Create();
    }

    public static class FormVertexEdits
    {
        public static IFormVertexEditFactory Factory { get; set; }
    }
}
