using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using WhereAreU.Core.Save;

namespace WhereAreU.Tests.EditMode
{
    /// <summary>
    /// Unit tests covering <see cref="JsonSaveService"/> round-trips, backup recovery, and schema migration.
    /// </summary>
    public sealed class JsonSaveServiceTests
    {
        [Serializable]
        private sealed class SampleSaveData : IVersionedSaveData
        {
            public const int LatestVersion = 1;

            [SerializeField] private int _version = LatestVersion;
            [SerializeField] private string _playerName = string.Empty;
            [SerializeField] private int _coins;

            public int Version
            {
                get => _version;
                set => _version = value;
            }

            public string PlayerName
            {
                get => _playerName;
                set => _playerName = value;
            }

            public int Coins
            {
                get => _coins;
                set => _coins = value;
            }

            public void Migrate()
            {
                if (_version < 1)
                {
                    if (string.IsNullOrEmpty(_playerName))
                    {
                        _playerName = "MigratedPlayer";
                    }

                    _version = LatestVersion;
                }
            }
        }

        private string _tempDir;
        private JsonSaveService _saveService;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "WhereAreU_SaveTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _saveService = new JsonSaveService(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }

        [Test]
        public void SaveAndTryLoad_RoundTripsVersionedData()
        {
            var payload = new SampleSaveData
            {
                PlayerName = "Hero",
                Coins = 42,
            };

            _saveService.Save("slot1", payload);

            Assert.That(_saveService.Exists("slot1"), Is.True);
            Assert.That(_saveService.TryLoad<SampleSaveData>("slot1", out var loaded), Is.True);
            Assert.That(loaded.PlayerName, Is.EqualTo("Hero"));
            Assert.That(loaded.Coins, Is.EqualTo(42));
            Assert.That(loaded.Version, Is.EqualTo(SampleSaveData.LatestVersion));
        }

        [Test]
        public void CorruptPrimaryFile_FallsBackToBackupFile()
        {
            _saveService.Save("slot1", new SampleSaveData { PlayerName = "GoodV1", Coins = 10 });
            _saveService.Save("slot1", new SampleSaveData { PlayerName = "GoodV2", Coins = 25 });

            var primaryPath = _saveService.GetSlotPath("slot1");
            File.WriteAllText(primaryPath, "{ corrupt json !!!");

            var loadedOk = _saveService.TryLoad<SampleSaveData>("slot1", out var recovered);

            Assert.That(loadedOk, Is.True);
            Assert.That(recovered.PlayerName, Is.EqualTo("GoodV1"));
            Assert.That(recovered.Coins, Is.EqualTo(10));
        }

        [Test]
        public void CorruptPrimaryWithoutBackup_ReturnsFalseWithoutThrowing()
        {
            var primaryPath = _saveService.GetSlotPath("broken");
            File.WriteAllText(primaryPath, "not-json-at-all");

            var loadedOk = _saveService.TryLoad<SampleSaveData>("broken", out var result);

            Assert.That(loadedOk, Is.False);
            Assert.That(result, Is.Null);
        }

        [Test]
        public void LoadVersionZeroPayload_RunsMigrationToLatestVersion()
        {
            var primaryPath = _saveService.GetSlotPath("legacy");
            File.WriteAllText(primaryPath, "{\"_version\":0,\"_playerName\":\"\",\"_coins\":99}");

            var loadedOk = _saveService.TryLoad<SampleSaveData>("legacy", out var migrated);

            Assert.That(loadedOk, Is.True);
            Assert.That(migrated.Version, Is.EqualTo(SampleSaveData.LatestVersion));
            Assert.That(migrated.PlayerName, Is.EqualTo("MigratedPlayer"));
            Assert.That(migrated.Coins, Is.EqualTo(99));
        }

        [Test]
        public void Delete_RemovesPrimaryAndBackupFiles()
        {
            _saveService.Save("slot1", new SampleSaveData { PlayerName = "A" });
            _saveService.Save("slot1", new SampleSaveData { PlayerName = "B" });

            _saveService.Delete("slot1");

            Assert.That(_saveService.Exists("slot1"), Is.False);
            Assert.That(_saveService.TryLoad<SampleSaveData>("slot1", out _), Is.False);
        }
    }
}
