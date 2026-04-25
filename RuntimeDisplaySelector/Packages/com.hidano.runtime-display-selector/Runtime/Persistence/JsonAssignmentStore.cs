using System;
using System.Collections.Generic;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Newtonsoft.Json をバックエンドとする <see cref="IAssignmentStore"/> 具象実装 (assignment-persistence Req 1.1)。
    /// Save / Load / Restore の 3 つの API を一箇所にカプセル化する。
    /// </summary>
    public sealed class JsonAssignmentStore : IAssignmentStore
    {
        public const string DefaultFileName = "runtime-display-selector.json";

        public const int CurrentSchemaVersion = 1;

        private readonly IDisplayAssigner _displayAssigner;
        private readonly IDisplayInfoProvider _displayInfoProvider;

        public JsonAssignmentStore(
            IDisplayAssigner displayAssigner,
            IDisplayInfoProvider displayInfoProvider)
        {
            _displayAssigner = displayAssigner;
            _displayInfoProvider = displayInfoProvider;
        }

        public bool Save(IReadOnlyList<AssignmentRecord> records, string filePath = null)
            => throw new NotImplementedException();

        public IReadOnlyList<AssignmentRecord> Load(string filePath = null)
            => throw new NotImplementedException();

        public RestoreResult Restore(string filePath = null)
            => throw new NotImplementedException();

        void IAssignmentStore.Save(IReadOnlyList<AssignmentRecord> records, string path)
            => Save(records, path);
    }
}
