using System;
using System.Text;
using Shouldly;
using UiPath.Cryptography.Enums;
using Xunit;

#pragma warning disable CS0618 // obsolete algorithms reachable via opt-in formats

namespace UiPath.Cryptography.Activities.Tests
{
    /// <summary>
    /// Pin the wire-format byte layouts so a future refactor cannot silently break
    /// historical ciphertext. Each blob below was produced by an earlier run of
    /// CryptographyHelper.* and is intentionally hardcoded — if any of these tests
    /// starts failing, the wire layout has moved and existing customer ciphertext
    /// in the wild will no longer decrypt.
    ///
    /// The marker plaintext / password / key are fixed; only the salt and IV inside
    /// each blob were randomised at capture time. Future encryption will produce
    /// different bytes (salt/IV are still random), but DECRYPTING these captured
    /// blobs must keep working forever.
    /// </summary>
    public class WireFormatStabilityTests
    {
        private const string Plaintext = "wire-format-stability-marker";
        private const string Password = "fixture-pass-stable-{!}";

        // Classic (Frozen): salt(8) ‖ IV(16) ‖ ciphertext. PBKDF2-HMAC-SHA1 @ 10,000 iter.
        private const string ClassicAesCbcBlob = "12D787E3818ABE0CA99AD3015FA71B0E1A5D737971CB25DCB5629C6556D0CE7BE9E03CF9DED3E7BE7CA7A36E83C764348C4569CD39BAD234";

        // Classic (AEAD): salt(8) ‖ IV(12) ‖ ciphertext ‖ tag(16). PBKDF2-HMAC-SHA1 @ 10,000 iter.
        private const string ClassicAesGcmBlob = "CB5CC5EDE5DB0961118FF88E03DB60D22B997C40012E6D073C38A5931214734F3548590391700A89F6619F2A54CEE9CC2D0E5E0CC595551416076C7E9715B803";

        // Owasp2026 (AEAD): same layout as Classic, PBKDF2-HMAC-SHA1 @ 1,300,000 iter.
        private const string Owasp2026AesGcmBlob_1300000Iter = "55B8B76EC51F317C05DB0227D549265AD7D595F072555A9E741700ABF6D41C74B0EE142238CC2739E12CF561B39CD05668CD050890EB0ED1DFF1BD2169F9A910";

        // OpenSslEnc CBC: "Salted__"(8) ‖ salt(8) ‖ ciphertext. PBKDF2-HMAC-SHA256 @ 600,000 iter.
        private const string OpenSslEncAesCbcBlob_600000Iter = "53616C7465645F5FD9652D18E7589DCF66B5643EF4F9FDD1612AEFD72D7BA232725936111004B08A29786D5B9E876CD0";

        // OpenSslEnc AEAD (UiPath extension): "Salted__"(8) ‖ salt(8) ‖ ciphertext ‖ tag(16). PBKDF2-HMAC-SHA256 @ 600,000 iter.
        private const string OpenSslEncAesGcmBlob_600000Iter = "53616C7465645F5FB6F179A6913F02F7CB6328DA9D8AE3109DD98963E45E457530DEAD3DE5ABE3E7518392A112F016E2FBB77AAF86913DBC2AE75DCC";

        // Raw AEAD: IV(12) ‖ ciphertext ‖ tag(16). No KDF.
        private const string RawAesGcmBlob_FixedKeyIv = "808182838485868788898A8B9BBF2498CD86A4C24E2688170FB04D8D20E4147741BB950821885C6BEF69959B17C57B58223D3C531F837D7E";

        // ────────────────────────────────────────────────────────────────────────
        // Classic — frozen byte-stable layout. Any change to PBKDF2 iterations,
        // salt length, KDF hash algorithm, or byte ordering will fail these.
        // ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Classic_AesCbc_FixedBlob_Decrypts()
        {
            byte[] decrypted = CryptographyHelper.DecryptData(
                EncryptionAlgorithm.AES,
                Convert.FromHexString(ClassicAesCbcBlob),
                Encoding.UTF8.GetBytes(Password));
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        }

        [Fact]
        public void Classic_AesGcm_FixedBlob_Decrypts()
        {
            byte[] decrypted = CryptographyHelper.DecryptData(
                EncryptionAlgorithm.AESGCM,
                Convert.FromHexString(ClassicAesGcmBlob),
                Encoding.UTF8.GetBytes(Password));
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        }

        // ────────────────────────────────────────────────────────────────────────
        // Owasp2026 — same layout as Classic, but caller-supplied iter count.
        // ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Owasp2026_AesGcm_FixedBlob_AtRecommendedIterations_Decrypts()
        {
            byte[] decrypted = CryptographyHelper.DecryptDataWithIterations(
                EncryptionAlgorithm.AESGCM,
                Convert.FromHexString(Owasp2026AesGcmBlob_1300000Iter),
                Encoding.UTF8.GetBytes(Password),
                iterations: 1_300_000);
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        }

        // ────────────────────────────────────────────────────────────────────────
        // OpenSslEnc — third-party interop layout. If THIS test fails, the cross-tool
        // interop guarantee that motivated the OpenSslEnc feature is broken.
        // ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void OpenSslEnc_AesCbc_FixedBlob_Decrypts()
        {
            byte[] decrypted = CryptographyHelper.DecryptDataOpenSslEnc(
                EncryptionAlgorithm.AES,
                Convert.FromHexString(OpenSslEncAesCbcBlob_600000Iter),
                Encoding.UTF8.GetBytes(Password),
                iterations: 600_000);
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        }

        [Fact]
        public void OpenSslEnc_AesGcm_FixedBlob_Decrypts()
        {
            byte[] decrypted = CryptographyHelper.DecryptDataOpenSslEnc(
                EncryptionAlgorithm.AESGCM,
                Convert.FromHexString(OpenSslEncAesGcmBlob_600000Iter),
                Encoding.UTF8.GetBytes(Password),
                iterations: 600_000);
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        }

        // OpenSslEnc CBC blob must start with the canonical "Salted__" prefix —
        // a test that catches any silent change to the magic constant or its position.
        [Fact]
        public void OpenSslEnc_AesCbc_FixedBlob_BeginsWithSaltedMagic()
        {
            byte[] blob = Convert.FromHexString(OpenSslEncAesCbcBlob_600000Iter);
            Encoding.ASCII.GetString(blob.AsSpan(0, 8).ToArray()).ShouldBe("Salted__");
        }

        // ────────────────────────────────────────────────────────────────────────
        // Raw — caller-supplied key + IV, no KDF. The fixed IV at the start of the
        // blob is the literal IV the captured encryption used; this also pins the
        // AEAD tag layout (tag goes at the END of the blob, not the start).
        // ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Raw_AesGcm_FixedBlob_Decrypts()
        {
            byte[] rawKey = new byte[32];
            for (int i = 0; i < 32; i++) rawKey[i] = (byte)(i + 1);

            byte[] decrypted = CryptographyHelper.DecryptDataRaw(
                EncryptionAlgorithm.AESGCM,
                Convert.FromHexString(RawAesGcmBlob_FixedKeyIv),
                rawKey);
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        }

        [Fact]
        public void Raw_AesGcm_FixedBlob_BeginsWithFixedIv()
        {
            // Pin that the IV the encryptor was told to use appears as the stream prefix.
            byte[] blob = Convert.FromHexString(RawAesGcmBlob_FixedKeyIv);
            byte[] expectedIv = new byte[12];
            for (int i = 0; i < 12; i++) expectedIv[i] = (byte)(0x80 + i);
            blob.AsSpan(0, 12).ToArray().ShouldBe(expectedIv);
        }

        // ────────────────────────────────────────────────────────────────────────
        // ML-KEM hybrid format, version 1: "UPKM" ‖ 0x01 ‖ parameter set ‖ ML-KEM ciphertext ‖
        // nonce(12) ‖ AES-256-GCM ciphertext ‖ tag(16). Each message was produced by
        // PostQuantumHelper.MLKemEncrypt for the fixed (seed-form PKCS#8) private key next to it.
        // ────────────────────────────────────────────────────────────────────────

        private const string MLKem768PrivateKeyPem =
            "-----BEGIN PRIVATE KEY-----\n" +
            "MFQCAQAwCwYJYIZIAWUDBAQCBEKAQIg17GQae2xRlidXbHsFCKvHs4rCuce80S3F\n" +
            "c4fCJb8Z8dT0UGM0X6z63GFgoMnNNdb9sLv+RvS2YRWKnLIX3Eo=\n" +
            "-----END PRIVATE KEY-----\n";

        private const string MLKem768MessageBase64 =
            "VVBLTQEBBw8XpoGOM18c5ueuwKGIbe82rDX6qpplLq7qIRBt91KXsNgObSqZYYn0KM7QrknMeUNhXforREhw4DztM2/UqSG8" +
            "5bUtaRJktyHQ0uRHY5lOsOZCuLWRTlpy08Y0hAsN/51HaCgBPklmtEjYWAzlVGAbOD7IdubKYL/Ct84JY4btGRuS90Rqbxmw" +
            "WrhdTaQr4dBT086WmvjLkJ02hVPZvjWardNqf8ClVMyA73tk/BpPCe/iwvfzmnPatYoCXeyu18KvjwQeStqkEq6jm/BQGIYV" +
            "GiIRzSbdh8EnsUVlP3Klh5bldOYS9xTYvyTvzleTo1hWPFrnLXk6lZTKvQL/nIdjowq36rtMNeo7xNyFUJBsJCjqQwl1kVqt" +
            "myS4PfdPTlXFanE6oPu+InnH3M667decK7jfZlCluOv/KsTVNqgl0Awf0AgiYhOvAa72/71124H2DYXHTdcOl5DBD4s5NbGt" +
            "PECzrn89az2zTTH6WFIRsV6t4dHf9w4dxkZKt9ToAUCSZ9AwO/1Ov4HJp6G7FuOrvivZo8hR8X3foTsPvbQKymFTvCUIQc1s" +
            "+npsm+keiCGwTfaYTeJm0aZHUnAjJY3p7YO9FzpHeb8YuFXdJmHCpkkPdbVCh72YdE9Lk00Di5hBUtG0g2I+FzwEtlgn1s5N" +
            "Ap55tuaLEN3hJuQFE+lBm6cfVQ+IRcDiQtVuupZztXNKkO5jqaVWim/5lwWRyhplBfWiI8oxVxjOx88qBFGXxqno/CSrgdnC" +
            "spyn8v7XnS5rxPJq9WPtrECVK5UfaBl6IF9fW5FmiaI2T202/nDz5SvO7Kr+c6j7cTQDBgYbSIqDbz7zmOWj3ytzPcH+3cuS" +
            "CciNP25e8cY+YEUhJM++64dZ8dTZfTYvVrIDU0VqQWvkX7X1oms2hL69OxNj/1klAucComXWJDejFM5mZsV/nJ2iufsx/U9M" +
            "ZQwvjSITeLrlov8jkajEOyE9IYJBJe2eyXO/1NSkN9s+hdy20raFbXsV5Gpp4DFuPjuRK/0cQ9k2xEX7LHNQ+nZQu8Ejpvr/" +
            "bl21BT9ThpoAUNqBTi6RyOukE6SOGzjZxuVzliFvKFK9m/0Gxt3YBryKLc1Jirhrx/0J2QWwcskfCWYpVYes9oaf4oPaTvBt" +
            "KGGoF7dQoOPjWGNRnG2T93YSKe68BU93ERx6hFWfNDQQe3Pu33mNEq9NczIpxLIt9H86toZPsy86a+cFyjfjm7Iaio3wCQll" +
            "H0MQP1/vFQ/2bhkhY1c0hzoAoHEYE5qk30w25fg7nJrUolDa1pYIvzCldFsnyMXaYHqbS8GepE6wTMMrBvnaTXxFbHoPHv/b" +
            "5/yJmWaQzFQyPnRPhqji/2Qm8+mvBqHY2aDiYZKa5ZXBVHzBUsE9H4dg+pWn7EiXoUAowJsTj/9jGpsnmGn7Sxnc6H+pkLyE" +
            "v8zrO8eKY821BtJTbP8nZLJ2JbE9fLWlXTEuw8zUAEuJwzP/f0VFy7C1lPTAYIRXJNJgdYwE6/QcIgbcVViKha8qcVZbvg==";

        private const string MLKem1024PrivateKeyPem =
            "-----BEGIN PRIVATE KEY-----\n" +
            "MFQCAQAwCwYJYIZIAWUDBAQDBEKAQMyz/kkVwXU/m+d21kmBZVdZh+ezfm+RnTkq\n" +
            "jI8NW9mlsyPoYzQkBDQirzHGdFxd71RBNvbI0s1aBx8QqvNYjR0=\n" +
            "-----END PRIVATE KEY-----\n";

        private const string MLKem1024MessageBase64 =
            "VVBLTQECgMs7ZAb1jQ6l3sKIBVEViY5HJlPF8FE4N91FFYuGsARqffpvkqvmx3aAZNR6ujDt2WUU25/tDbEVAlBesl1kAfij" +
            "25UVL3ZVy3lWIqO0Ic3PdgWuAUqs3QooWDX4sXnbY5QfJ9HO9m0MV28aJB6HE4CjSc7+ajw8+1yo8muq/DBm9DlSVvWCS/ti" +
            "kBzzYjuhf73X2EP+6JfDgDd5QvCXTtOi4pFFqOIyCduplxM6LeSqWmShocgSDi8WdoeT9jFF0k71GZchHQLKhySo88uiqYlj" +
            "GOeGpRV0KugHtGtHAUfF010fr/cfVyuWfpNtPXf/Eb9D3bd21gag8rXGxq+Jh72BBYzxp2ilfhVNKmBya5yS0YLnESlH/MQN" +
            "vsP1VRUrrnjUmLF7xWPu4Px8uhPfFlClXGg1/QDCKr9wYAbjG4S5PC1TBqn4LpnV7MmxE3hOinxeCzNf+7IVq4sXFmhL8syP" +
            "jCr4wGyoW15YkOg3q1PgG6TxdyTd3lLo2Vp7DyO1ZmZfHbzJ2ZAm26yzFAyGGmFHb00BWXRhcaoCNV8xydToy4AIGBuS5Na8" +
            "BUSG9/zAyjApHMdYQcLwqIMZaLjp8o/gElIUDZQcXGUH7B3lzt5KfF4JV0vOwVboB24Tp9d1ArCyn5E38alEvOGlipE+aDVr" +
            "JZ/NOxsQ5Xh7Jbv9fRqc52z8IxKQF0RZFMs5HpfI0R7RswsFZHCeyHlupuwy+Q0jSmnBhLO6y66nqGqkz4iursJK57vnkHwV" +
            "4DCOSPDDDqQG8JnfA5mLoVRkZtB8IpYyWNyLgRFnGd+vTDo5EROhxdKAHkXBKOumihis6wH/vQWPbarUEcfHjLNjcV1r6otR" +
            "OnKyo5ihgVEcC1hRZfPcjyhs9t6pTMcIazqXesWV/BZWrkTpOdjK3ysYmAjJKqJFyWpiTgTep11AXp4zffUHmDe0bG0T3FHA" +
            "/+IhGVC+boDGgv78AYbdwnpnp6iKtNy793YiMkHJw9Tm1UOPNNHVgWTrJuVFygOTCthE+lZrlSM9TNeACHz30mzD4PmOilTq" +
            "woawmhkc73OtS4le56NhhphHQo3eYG9xXTHBk5mIwFpAHX8DkUFKSKXYbX935rVDLDdU9eoTFifdzwsrVsEmDpYM/5Mn8d8B" +
            "nHfvYOMnA/AlelaCp0cVdFLOfTWunXF12M0sfgm+5D4b1nFpyOIsQ34JosCZnLp3vxJQ9cMVrIUzC6pGQnaljdlhKG4Zx3dA" +
            "BVt25kCnSMXzPsVkCgmR6BzuG5von0DucwVOe2YkxCIOL6zqDyfILZOWcoyHprwsx5eKzT1j+62OGkE6d1MdDsHYFF0czwS0" +
            "7JeWZpg6puuEntFUUbiroiQf16Njm60Somo1iuyyNrksgPL6kWZRaXbibjF2yaTjjaQKRYza/lQNLWHTp/qKsIMHqQXUL7Eg" +
            "pctsr7EsxX4k+JIn7oqxNZP/Qa5Pj88hF7ak/JJV7RjOGNiGYC7Sqwo3fZUxtSPQ6+aIj5/Y0DPGQQYj2xg1x7540glq3jtp" +
            "BziFwG2f666DGvjtdbJWDf6CDHTIVty2lty8kJ2mPSenzIj17JD2IdoX2c3gweR/mn1tSgnDfbrFIgMp/1+KQjZ8GZPMTyKn" +
            "8xN50MBk8OEaBcKblSgE11Hi1HbPUeLuZ0MbtyzG7/HdZhuWBrRi83jk/D2CAcXbWZKXoLmuJErDLDw6RJT1xEp/+vtwjW3a" +
            "QuwwVltnwrLg9owiZGcA9McXXJ1P5oDHJcgJyFWOvjyO4i/vNG0qIvANFRbgaDuIzBKgTutNrtIAAauToDDBLptVU959CUBl" +
            "VCDBBMwvJFVLwOGukDYGjzU3PjihXqnzWiWEbeNWWgVyaFRVql/wNddJHBZAVxaKkqO7znBsObMZc3SK4XoUChlrcKEf/Rzt" +
            "7DTpTJsScKdsq+by5MNQ0oO+yGtNBu0EIbLhczlUiXdI/DFBi6co3fCABMHwJ+2MVyZW3XvkN/OUdNYAkAWU7AQcQk7mf/pr" +
            "E5zGCuW/yTMMQnLZd+z0nfd1KoWDayRvarlVOcj2+COEYIqX3PP0216OsHS0H7FEXHlOeWp6aJK+RkCSm/vmsHWqrwYhzIJg" +
            "u+rpiYaFx+NC2ZmGV5JbtZN6HTrH7HdwTlHGiWeOqNZWupSidf63Gc6T2AFmrA==";

        [Theory]
        [InlineData(MLKem768PrivateKeyPem, MLKem768MessageBase64)]
        [InlineData(MLKem1024PrivateKeyPem, MLKem1024MessageBase64)]
        public void MLKem_FixedMessage_Decrypts(string privateKeyPem, string messageBase64) => PostQuantum.PostQuantumTestSupport.RunWithMLKem(() =>
        {
            byte[] decrypted = PostQuantumHelper.MLKemDecrypt(Convert.FromBase64String(messageBase64), privateKeyPem, password: null);
            Encoding.UTF8.GetString(decrypted).ShouldBe(Plaintext);
        });

        [Theory]
        [InlineData(MLKem768MessageBase64, 0x01, 1088)]
        [InlineData(MLKem1024MessageBase64, 0x02, 1568)]
        public void MLKem_FixedMessage_HasTheDocumentedLayout(string messageBase64, byte parameterSet, int kemCiphertextSize)
        {
            byte[] message = Convert.FromBase64String(messageBase64);

            message.AsSpan(0, 4).ToArray().ShouldBe(new byte[] { 0x55, 0x50, 0x4B, 0x4D }); // "UPKM"
            message[4].ShouldBe((byte)0x01);                                                  // format version
            message[5].ShouldBe(parameterSet);
            message.Length.ShouldBe(6 + kemCiphertextSize + 12 + Encoding.UTF8.GetByteCount(Plaintext) + 16);
        }

        [Theory]
        [InlineData(PostQuantumKeyAlgorithm.MLKem768, 0x01, 1088)]
        [InlineData(PostQuantumKeyAlgorithm.MLKem1024, 0x02, 1568)]
        public void MLKem_NewMessage_HasTheDocumentedLayout(PostQuantumKeyAlgorithm algorithm, byte parameterSet, int kemCiphertextSize) => PostQuantum.PostQuantumTestSupport.RunWithMLKem(() =>
        {
            var keys = PostQuantumHelper.GenerateKeyPair(algorithm, null);
            byte[] message = PostQuantumHelper.MLKemEncrypt(new byte[] { 1, 2, 3 }, keys.PublicKeyPem);

            message.AsSpan(0, 6).ToArray().ShouldBe(new byte[] { 0x55, 0x50, 0x4B, 0x4D, 0x01, parameterSet });
            message.Length.ShouldBe(6 + kemCiphertextSize + 12 + 3 + 16);
        });

        // ────────────────────────────────────────────────────────────────────────
        // OWASP iteration constants — pinned values so an accidental edit to the
        // private constants in CryptographyHelper will fail loudly.
        // ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void RecommendedIterations_PinValues()
        {
            CryptographyHelper.GetRecommendedIterations(SymmetricWireFormat.Owasp2026).ShouldBe(1_300_000);
            CryptographyHelper.GetRecommendedIterations(SymmetricWireFormat.OpenSslEnc).ShouldBe(600_000);
        }
    }
}

#pragma warning restore CS0618
