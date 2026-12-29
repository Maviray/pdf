using System.Security.Cryptography;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class TestImagesTests
{
    // The checksums of the files make_images.py wrote with Pillow 13.0.0 and libjpeg-turbo, recorded in the P2.11 log, the
    // textures' in #232's, the landscapes' in #235's plan, the GIFs' and BMPs' in #250's, the WebPs' in #251's and #252's,
    // and the TIFFs' in #253's. A replaced or re-encoded file fails here before any image test can pass for the wrong reason.
    [Theory]
    [InlineData("cmyk-adobe.jpg", "9105f8a09120200410515edd53ab9cfdf62e91318a9c60585d5c7fa06ab0347c")]
    [InlineData("cmyk-plain.jpg", "14065b699256cb3dc5cac067953edca8ddf8138d4e377c4a565f58c9e951d1e5")]
    [InlineData("extended.jpg", "f2b6016a3208bbddb550a7c6811ee2d5b9fa9ad085b22b00f1a5e2b33a93c8fd")]
    [InlineData("grey.jpg", "8ea11c7c93f925a330a512570c34c152580168bec6c9a6998d2b940d9bdb793d")]
    [InlineData("landscape-420.jpg", "9f29b8d5cf817c4cd7931b3dc20ae6def29fcff074cfffadd8cd96c18ddeec0b")]
    [InlineData("landscape-444.jpg", "c61d6cd78d91428afe363e0c469008f223bedbdcffea67a364bb3ab108f5bcc1")]
    [InlineData("landscape-cmyk.jpg", "b079eeb59044ceecd96e231ca04e2850ff8adeb39e6fe86a9eaba1c69c733bfa")]
    [InlineData("landscape-grey.jpg", "8d4f46e9c4c6d84e46821fb8f30888a92fd736d70a0b0a4bfd92705a4a977e2b")]
    [InlineData("landscape-lossy.webp", "e1cbea3592ae823d81e9a1f0fe59a57aecc66b8145e0e3667b3a6202add2de5c")]
    [InlineData("landscape-orientation-6.jpg", "da698fd0179d22643030bae74c0b878cd7099e2954412faae2b567049790daf3")]
    [InlineData("landscape-progressive.jpg", "4c000a58d9fd74b156fa8b2548a98b1f5317405fb1ac12193bda696ff6d05005")]
    [InlineData("landscape-restarts.jpg", "bf83c50af46103594b0e499f2e7019164a9eeca0380cd142fec2df9f97db82de")]
    [InlineData("metadata.jpg", "905b919ecd7a9211d98ab6b2422572304b97b766d84814baebe60f751514a625")]
    [InlineData("orientation-1.jpg", "d21badbe9745e8e3e028cf91b580f6249f93c523b12c771794d138788e16ceed")]
    [InlineData("orientation-2.jpg", "27dcc83d6ef704657e184aca0d19e37fa7d2eb0054a37a5d1d80ca878b612bdb")]
    [InlineData("orientation-3.jpg", "0fea69b8c7d78374b4ac16bd7768c72410e44ca9bd776812efdd96d1f7c6b9c8")]
    [InlineData("orientation-4.jpg", "dbe0980382723bd3759af98f2d0f29b4585db729e7af904d6249f9d751436ec8")]
    [InlineData("orientation-5.jpg", "e645f75de9f0911c1545cff1465fffb9199ad7af44b6ed505e07c7b93ba92b99")]
    [InlineData("orientation-6.jpg", "5dbedb071950cfef3b0b3b57c2e08078f8772ff88aad1ee914266abcddb15442")]
    [InlineData("orientation-7.jpg", "04f5b4204d6f1780151ffd74932a08432199d44ee567fed592da7d2d76aef269")]
    [InlineData("orientation-8.jpg", "e57cce279e2ca0358b91e964d0db25f297a3a80bee47abfc722d5a91f030076c")]
    [InlineData("progressive.jpg", "98936efe8eda92f649a9158a90a5e558bbbc99d58163ca93fa2df9cac5332542")]
    [InlineData("rgb-144dpi.jpg", "33a4cfdfebe3ca30d7a8d5ec9c541f34a8e4ca4794eab62fe398ac2f48f8cea0")]
    [InlineData("rgb-ids.jpg", "1c059f70ddb22cfba0e9fe9c162f041658aee25540f5d51cc5f9819ecd16deca")]
    [InlineData("rgb.jpg", "b292272cc39ffe12a4fe7bc5d80dae86bb8d348029790e82c189dadf9fa52a10")]
    [InlineData("texture-1-bit.bmp", "96ce9d92ae317e08dbd546543a7b81e7d130cdb94306bc02f22736ba5ff5c244")]
    [InlineData("texture-32-bit.bmp", "d83fd000bbb4b3209cc53b3ef3d8de17409e5bf84e5798d790501ca0d80a3a26")]
    [InlineData("texture-420.jpg", "a6b7b7851637266c36ff6fb12151c6a1e91eb665e45231ffde289dec60bd5e22")]
    [InlineData("texture-422-restarts.jpg", "bf9b99959bdf923a6b832499fe86a661fb05e023e6da393d9cb2ff98d608989a")]
    [InlineData("texture-444.jpg", "9eb3bf9cbea1a9e1ce44e2fdebc012f597936a838647535edc23e7a070e313ac")]
    [InlineData("texture-cmyk-progressive.jpg", "a5b33143f62d44052accfaad4d4c4aedb3512333bbf269eefc0a63815f23e29f")]
    [InlineData("texture-cmyk.tif", "0efdb9307700b9d65905ad1521c74cffd4620aac18ae20d0c7b6ff6b7e40b788")]
    [InlineData("texture-deflate-16.tif", "3f5734f3250f79c73d8f6dc138c562d10c6b45b1929b218a62584f70a1913052")]
    [InlineData("texture-frames.gif", "7bfdb64f31d7b268f643a6f75727c2157b990b78c6d541b134f538e535d43c90")]
    [InlineData("texture-grey.bmp", "a66c8329a9166c826ab080da0032c8de1bfe2f36a9962f1e27379c2fa25af452")]
    [InlineData("texture-lossless-alpha.webp", "56f2782fa427f4fd23ddf824f9afc0e5e598a7ace77c593d576e09924d3a179d")]
    [InlineData("texture-lossless-frames.webp", "03c0bd3463c8dfc5912a095d9cc616fa68c5235841f4ab703b72fda9f766e9a6")]
    [InlineData("texture-lossless-palette.webp", "a212a6acf7a242a1ffc80c11a80f8ffdc91b84f0660c2d2199c87a2a89068eeb")]
    [InlineData("texture-lossless.webp", "1febe96fb601dc05efcd965fb6402c2d9c85a05c62ec1a7f9349f0c5bb4e918d")]
    [InlineData("texture-lossy-alpha.webp", "6f791b5a5644fdb513c0fb28d5f77e8f1052a246dfe0b00d4ada400b54b883cf")]
    [InlineData("texture-lossy.webp", "6c661adddd2e3bc69190f672688281156025f7a67c653cabdc32f8e5d4137309")]
    [InlineData("texture-lzw.tif", "8b4b9cd165507c137512a9d22124a29c17f2b3078ed45c6a160d4b0d1d7716d5")]
    [InlineData("texture-packbits.tif", "479b9530cc3bac8435c0f804e439ea993029c1753de806e378e5ba63170d9e3e")]
    [InlineData("texture-pages.tif", "77b589af9c2a7078bc7736640c213d0cb5745227c89aa96deadd37e0d4b2c055")]
    [InlineData("texture-palette.bmp", "0a08933b57065677b7c64c93538cc007471d4640c793cf991fb0407c1c6ebf72")]
    [InlineData("texture-progressive.jpg", "c45dba86e1020a2fe728814fcb06c4dd8e7e707dbac36cab06daeafcb13e4892")]
    [InlineData("texture-rgb.bmp", "981dd07d3bc5653c2e76a6121a044e40c52ce2851e558d460c6c7b0bd6e59028")]
    [InlineData("texture-transparent.gif", "e7dc1f630960709fe7123d2fafb2363e4c5b4f5af3c79529b0a9a5c99ad3aab7")]
    [InlineData("texture.gif", "e678fc72c0e893b865abb86caef6478fba41b38b87d640a355e7111d6d518ac4")]
    [InlineData("tones.jpg", "6d05fb81950ae0c5bcbb7f33f7445d3b1be9d28301f27e9d7662f220fb7a3628")]
    public void ImagesAreTheRecordedOnes(string fileName, string sha256) =>
        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(TestImages.Bytes(fileName))));
}
