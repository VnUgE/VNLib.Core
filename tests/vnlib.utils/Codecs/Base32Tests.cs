/*
* Copyright (c) 2026 Vaughn Nugent
* 
* Library: VNLib
* Package: VNLib.UtilsTests
* File: Base32Tests.cs
*
* Base32Tests.cs is part of VNLib.UtilsTests which is part of the larger 
* VNLib collection of libraries and utilities.
*
* VNLib.UtilsTests is free software: you can redistribute it and/or modify 
* it under the terms of the GNU General Public License as published
* by the Free Software Foundation, either version 2 of the License,
* or (at your option) any later version.
*
* VNLib.UtilsTests is distributed in the hope that it will be useful,
* but WITHOUT ANY WARRANTY; without even the implied warranty of
* MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU 
* General Public License for more details.
*
* You should have received a copy of the GNU General Public License 
* along with VNLib.UtilsTests. If not, see http://www.gnu.org/licenses/.
*/

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VNLib.Utils.Codecs.Tests
{
    [TestClass()]
    public class Base32Tests
    {

        [TestMethod()]
        public void Encode_Decode_RoundTrip_ProducesExpectedOutput()
        {
            const string base32Encoded = "JBSWY3DPEBLW64TMMQQQ====";
            const string base32Decoded = "Hello World!";

            byte[] rawBytes = Encoding.UTF8.GetBytes(base32Decoded);

            // Decode the known encoded string and confirm bytes match
            byte[]? fromString = Base32.Decode(base32Encoded);
            Assert.IsNotNull(fromString);
            Assert.IsTrue(rawBytes.SequenceEqual(fromString));

            // Re-encode the raw bytes and confirm output matches   
            string toString = Base32.Encode(rawBytes, includePadding: true);
            Assert.AreEqual(base32Encoded, toString, ignoreCase: false);
        }

        static readonly string[] Rfc4648VectorPlaintext = [
            "",
            "f",
            "fo",
            "foo",
            "foob",
            "fooba",
            "foobar"
        ];

        static readonly string[] Rfc4648VectorEncoded = [
            "",
            "MY======",
            "MZXQ====",
            "MZXW6===",
            "MZXW6YQ=",
            "MZXW6YTB",
            "MZXW6YTBOI======"
        ];

        [TestMethod()]
        public void Encode_Rfc4648_Vectors()
        {
            for (int i = 0; i < Rfc4648VectorPlaintext.Length; i++)
            {
                byte[] plain = Encoding.UTF8.GetBytes(Rfc4648VectorPlaintext[i]);
                string encoded = Base32.Encode(plain, includePadding: true);

                // encoded string should match
                Assert.AreEqual(Rfc4648VectorEncoded[i], encoded);
            }
        }

        [TestMethod()]
        public void Decode_Rfc4648_Vectors()
        {
            for (int i = 0; i < Rfc4648VectorPlaintext.Length; i++)
            {               
                byte[] plain = Encoding.UTF8.GetBytes(Rfc4648VectorPlaintext[i]);
                byte[] decoded = Base32.Decode(Rfc4648VectorEncoded[i]) ?? [];

                // Decoded binary should match
                Assert.AreSequenceEqual(plain, decoded);               
            }
        }

        [TestMethod()]
        public void Encode_EmptyInput_ReturnsEmptyString()
        {            
            Assert.AreEqual(
                string.Empty, 
                Base32.Encode([], includePadding: true)
            );
         
            Assert.AreEqual(
                string.Empty, 
                Base32.Encode([], includePadding: false)
            );
        }

        [TestMethod()]
        public void Decode_EmptyInput_ReturnsNull()
        {
            {
                byte[]? decoded = Base32.Decode(string.Empty);
                Assert.IsNull(decoded);
            }
            {
                byte[]? decoded = Base32.Decode([]);
                Assert.IsNull(decoded);
            }
        }

        [TestMethod()]
        public void Decode_NullInput_ReturnsNull()
        {
            byte[]? decoded = Base32.Decode(null);
            Assert.IsNull(decoded);
        }

        [TestMethod()]
        public void Decode_LowerCaseInput_DecodesCorrectly()
        {
            string encodedLower = Rfc4648VectorEncoded[6].ToLowerInvariant();
            byte[] expected = Encoding.UTF8.GetBytes(Rfc4648VectorPlaintext[6]);

            Assert.AreSequenceEqual(expected, Base32.Decode(encodedLower));
        }

        [TestMethod()]
        public void Decode_InvalidCharacters_ThrowsFormatException()
        {          
            Assert.ThrowsExactly<FormatException>(
                () => Base32.Decode("!!!")
            );
        }

        [TestMethod()]
        public void Decode_InvalidPadding_ThrowsFormatException()
        {            
            Assert.ThrowsExactly<FormatException>(
                () => Base32.Decode("MZXW6YTB!")
            );
        }

        [TestMethod()]
        public void Encode_GetMaxBufferSize_MatchesActualLength()
        {
            for (int size = 0; size <= 65; size++)
            {
                byte[] data = new byte[size];

                int max = Base32.GetMaxBufferSize(size);
                int actual = Base32.Encode(data, includePadding: true).Length;       

                Assert.IsLessThanOrEqualTo(max, actual, $"Size {size}: actual {actual} > max {max}");
            }
        }

        [TestMethod()]
        public void RoundTrip_RandomData()
        {
            for (int i = 0; i < 100; i++)
            {
                int length = RandomNumberGenerator.GetInt32(1, 257);
                
                byte[] original = new byte[length];
                RandomNumberGenerator.Fill(original);

                string encoded = Base32.Encode(original, includePadding: true);
               
                Assert.AreSequenceEqual(original, Base32.Decode(encoded));
            }
        }

        [TestMethod()]
        public void Encode_Decode_WithPaddingDisabled_RoundTrip()
        {
            byte[] original = Encoding.UTF8.GetBytes("Hello World!");
            
            string encoded = Base32.Encode(original, includePadding: false);
            byte[]? decoded = Base32.Decode(encoded);
            
            Assert.IsNotNull(decoded);
            Assert.AreSequenceEqual(original, decoded);
        }       

        [TestMethod()]
        public void GetDecodedSize_IsGreaterOrEqualToDecodedLen()
        {            
            for (int i = 0; i < Rfc4648VectorEncoded.Length; i++)
            {
                string encoded = Rfc4648VectorEncoded[i];
              
                byte[]? decoded = Base32.Decode(encoded);                
              
                // decoded size should be at least as big
                Assert.IsGreaterThanOrEqualTo(
                    decoded?.Length ?? 0, 
                    Base32.GetDecodedSize(encoded.Length)
                );
            }
        }
    }
}
