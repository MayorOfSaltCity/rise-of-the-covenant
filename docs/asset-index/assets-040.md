# Local assets: HD texture maps

[Index](../asset-index.md)

Imported 131 image maps from 29 local archives in Downloads. Original filenames and image bytes are preserved; each set has its own folder under Assets/World/Textures/HD/. Blender files remain in the original archives outside Assets.

## Import settings

- Original 4K image files are preserved. Import size is capped at 2048, with mipmaps, repeat wrapping, bilinear filtering, anisotropy 8, and standard compression, matching existing project texture import settings.
- Albedo maps use sRGB. Normal maps use the Normal Map importer with no green-channel flip; these are OpenGL normals. All other maps use linear sampling.
- Roughness maps are raw roughness, not Unity smoothness. Convert with smoothness = 1 - roughness when integrating materials. No packed terrain mask maps have been generated.
- Textures are available for material integration; no terrain layers, material assignments, terrain painting, scenes or world geometry were changed.
- Payloads and Unity metadata remain local under the existing Assets ignore policy. Restore these together on another machine to preserve the GUIDs below. SHA-256 values identify the extracted image bytes; they are not Git blob IDs.
- Set names describe the downloaded assets. No specific sand, snow, mud or ash set was found in these archives; macro_flour has not been relabeled as snow.

## Texture inventory

| Path | Map | Bytes | Unity GUID | SHA-256 |
| --- | --- | ---: | --- | --- |
| Assets/World/Textures/HD/aerial_rocks_02/aerial_rocks_02_rough_4k.jpg | Roughness | 5292573 | 7554bdb4847c417a95bd598553d720d7 | c089e713c509a4d347c664932dbabd703bf5abb1468a5059f187f6df5c92d4ae |
| Assets/World/Textures/HD/aerial_rocks_02/aerial_rocks_02_diff_4k.jpg | Albedo | 9637440 | a21d633be6c84a46b60bc6d25570dc84 | 51bbf941f0f096d627811055bc826d04ea6506c0387c72a57267fcda10ae7e83 |
| Assets/World/Textures/HD/aerial_rocks_02/aerial_rocks_02_disp_4k.png | Height | 22634032 | 31dcad64b99a4496a8a6b4157ba0dc0e | 1a851a2577dce00f2a22005b00ef7d8341bd0e4cfc454ff81857c054cfd7cfe3 |
| Assets/World/Textures/HD/aerial_rocks_02/aerial_rocks_02_nor_gl_4k.exr | Normal (OpenGL) | 32442694 | 8ed4c0f5f5854083b7ce7897857bc19c | 40488d0642388b4ca7e2393efb0e7c58aaf8be3677ca7b62fe1e9130fb70db32 |
| Assets/World/Textures/HD/brown_leather/brown_leather_disp_4k.png | Height | 32495503 | 72c3a536cc414b239c06a1b23c1e26d2 | 0bc4379e25495cdc95c1fd9bcff047ad7e41a93952da9d5cf3310afdc44d4f6a |
| Assets/World/Textures/HD/brown_leather/brown_leather_nor_gl_4k.exr | Normal (OpenGL) | 21442623 | 6ab6629a3c9c4339810190f6d3474bea | 2464773123591ec23fa16f97344be1dba254eb4f212320f09539e9230aa99cff |
| Assets/World/Textures/HD/brown_leather/brown_leather_rough_4k.jpg | Roughness | 10471713 | 0e09f2e626c14f96a743a3502cb939e5 | b8c97b6f150ff3ef36b66bfbb9859618a5fd385b1c23b9821233a838b4e8d126 |
| Assets/World/Textures/HD/brown_leather/brown_leather_albedo_4k.jpg | Albedo | 7725981 | 2fd17f6d7a9c4db09adca807c25f030b | 0f126e18988acac12ec9489faa300507bf4d274dbde3c3447296d210b7561b4a |
| Assets/World/Textures/HD/cobblestone_floor_09/cobblestone_floor_09_diff_4k.jpg | Albedo | 13626815 | f25d429532f34fe4821dadc548f3ea49 | c48df19538d5acd9f825c8431e0be12af8039720fed4b74877ec3863d88aa5ba |
| Assets/World/Textures/HD/cobblestone_floor_09/cobblestone_floor_09_disp_4k.png | Height | 24876605 | c212fb442b8541ce8f2df5cb7831833e | 90de887a15070cf54f4019658756e3696e077e53ab1fe34c1c94472941dfa092 |
| Assets/World/Textures/HD/cobblestone_floor_09/cobblestone_floor_09_nor_gl_4k.exr | Normal (OpenGL) | 31300366 | 15feb704dcff456f9144a0f12e571ecb | 555806d3992ff7a841249145b7101f524a3f5fc9481a86b4104a01e27d97e1de |
| Assets/World/Textures/HD/cobblestone_floor_09/cobblestone_floor_09_rough_4k.exr | Roughness | 8529581 | 6ff42b2269014a5680c75cb4e831023c | 697ce03bd3b9e4ae88a388243ee4fa072af7cdca1335d3cddda3417a8cffafe1 |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_anisotropy_rotation_4k.png | Anisotropy rotation | 27127659 | d179f8a146c944c19b765c4fc0eaa05a | c7bea1d8e24c1039a4b89dce26401169fa6689ccdedf0c9718b011e366ffaed7 |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_anisotropy_strength_4k.png | Anisotropy strength | 27559273 | 6baa91ce12d043eea57f9073e46f7ba2 | 6dde07ac33dc7e72c9fa17ecc40bdee89bb7ac83793f134194d24b2447ccef4c |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_diff_4k.jpg | Albedo | 8661746 | b2f5664174994dfbb64a114602230d28 | f04e6684bc76d5d0676a724ee84e7bcc2ebb84c334d8e37ca1f783e5e354a366 |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_disp_4k.png | Height | 21443859 | 18f1cfd5d0d2454b89bbe3657b1a1bfa | 98638dbd38e3bec6c6ea2e13d1ff3a0bc1257335cc79f138046b3ced2f378ad6 |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_metal_4k.exr | Metallic | 8308546 | c3f4e113fc8d4984990c8ee30e245e14 | d2c20313a638e2d7337cc3c57dea53589ca7dda039dfed4f1a4130a1fde4a6c1 |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_nor_gl_4k.exr | Normal (OpenGL) | 18487111 | dff8f72558664922abfb9c942e25094a | 77744e627d51f1ea309f48a74b770ae4859b8d041d9ef9af7d03b25dfeb70506 |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_rough_4k.exr | Roughness | 10908650 | 52e601d9bdd04ed78e7fcbd0ee1394fe | ae81520881f3065c534651eb71468de29ef633d480ac86b6dba9499b8ab6632b |
| Assets/World/Textures/HD/curly_teddy_checkered/curly_teddy_checkered_spec_ior_4k.png | Specular IOR | 25565056 | e07ba22a1ee74abca610617a4e4f84a0 | a11d8d86d2f328d84977a0d84bcb7bc565e454473a6b4012298bcdfee2e65ca4 |
| Assets/World/Textures/HD/dark_rock_02/dark_rock_02_diff_4k.jpg | Albedo | 9601413 | cc4e30c8e56a4f349b2056910614599f | b5ac415b6eb3ee41139f1f7d2f1106a6d6061b05fa03e9b358cf9365130a07ee |
| Assets/World/Textures/HD/dark_rock_02/dark_rock_02_disp_4k.png | Height | 18721894 | e548fd4aae96442697f73c540619903b | 828bc0b762c67175d38fd6987fafd27728ac960e79a3a3ba0ea5f5fb065e2c56 |
| Assets/World/Textures/HD/dark_rock_02/dark_rock_02_nor_gl_4k.exr | Normal (OpenGL) | 30266566 | 5f595e7fdfa345548c142c40a137f4fa | 241f2dc130ef87f4a262dc37b6518707f0e5a4b7c1778ff18bb283dcd8874d5f |
| Assets/World/Textures/HD/dark_rock_02/dark_rock_02_rough_4k.exr | Roughness | 7523256 | 8feff0728fcc4de1ad4cbe4d1c678914 | ed47aebc4079760512ac93c4f2d0255ad9388e965675549d9aa4705d7f39930f |
| Assets/World/Textures/HD/dark_rock/dark_rock_diff_4k.jpg | Albedo | 8451552 | c3d021baa43c4dbc9940383c69ad28e6 | abbda0b032a08d1f551a9cca61be38ba2f19d34d77487408710cd6664ca58174 |
| Assets/World/Textures/HD/dark_rock/dark_rock_disp_4k.png | Height | 19710931 | 885935b1d2554090ab347919ba4ffbde | abef75a7e55e1190b13abdb02af34d3b817e1c910797fd0d57d8d7c6d44d5b4d |
| Assets/World/Textures/HD/dark_rock/dark_rock_nor_gl_4k.exr | Normal (OpenGL) | 29587363 | 5754c5f9e81b4d169838d228aad4d325 | 2dbeee6680123a90ba47f625f0041314dc899ae9da02a8ea2983453685f318d4 |
| Assets/World/Textures/HD/dark_rock/dark_rock_rough_4k.exr | Roughness | 8761608 | 0dd8b9b5c8714e77bae49c13ef5c647f | 5313e2ae315fdab3270f4487692597dc1b1a51dfdfa54a0cd52599a2d6941169 |
| Assets/World/Textures/HD/dry_river_pebbles/dry_river_pebbles_diff_4k.jpg | Albedo | 12143878 | 1df53e673ac04284bbad7073cdfe7522 | 7b338f289eefae50d653b7726c8c740ecf542bdbe00a435b6c7f2afdbb71d4a1 |
| Assets/World/Textures/HD/dry_river_pebbles/dry_river_pebbles_disp_4k.png | Height | 22449623 | a21322799a4c454ab9838598c1b3c68a | 1cedbc94a067f32efd76e7666c6b50b954b24da4e9532d87b38cf65f806d9462 |
| Assets/World/Textures/HD/dry_river_pebbles/dry_river_pebbles_nor_gl_4k.exr | Normal (OpenGL) | 33340733 | 4cf551c0723744ddb74942f5c9f1b16c | 64ac4392565aa04db848c9f2183af3c1a022e32b3ba57fa297bb4ed1e1272a64 |
| Assets/World/Textures/HD/dry_river_pebbles/dry_river_pebbles_rough_4k.exr | Roughness | 8136113 | 68e0cd74aed346f8a7ac891aa6335d67 | c07bc3380c5c44612d9aad3966a81efbc192458f944f2e51c9b0cfcfb7eece0a |
| Assets/World/Textures/HD/fabric_pattern_07/fabric_pattern_07_col_1_4k.png | Albedo | 100434390 | 918cc791f4a0486b9a026250e3eec469 | 6aff5a32a6c76698c60ce48e6322ced2499a1ce6d01613c4d60dc97038022d3f |
| Assets/World/Textures/HD/fabric_pattern_07/fabric_pattern_07_rough_4k.jpg | Roughness | 4678448 | 2de717f35dae41e9877522b5a016d37e | 50344efa7f6e783a2a42ccae3ea5c0ec2ca6323860cdf92c6d1ce21b2be3028c |
| Assets/World/Textures/HD/fabric_pattern_07/fabric_pattern_07_nor_gl_4k.exr | Normal (OpenGL) | 15936940 | e6dd733ee687471bb9f7f3d87cdc7a8a | f64e2daa13cc4e2a71a1a6dfc7b560ee10ae0fcc56630fded067ddc50c96d50a |
| Assets/World/Textures/HD/farm_furrows/farm_furrows_diff_4k.jpg | Albedo | 11250507 | 23637ab52a51448f87b3638f9d8a45c1 | d0eda78a831a95a2d24d6e1d3c280777f30b46c0666355d3e65efefcc30b4b6f |
| Assets/World/Textures/HD/farm_furrows/farm_furrows_disp_4k.png | Height | 23329421 | 8b2a9229e6de4f89bad91fd80c1a1bf6 | 9edd6f85dcfddacfa5e617331126c45d44c009bee3b565d49db2e1a4a2a383bc |
| Assets/World/Textures/HD/farm_furrows/farm_furrows_nor_gl_4k.exr | Normal (OpenGL) | 36650017 | 1e2615229b7f401a9c7a2e1ba727a93a | 1ea9d79e52ff680c95db1759c127be7c4f2ea1912f4d7ca1a3e854d1b506fd6d |
| Assets/World/Textures/HD/farm_furrows/farm_furrows_rough_4k.exr | Roughness | 6206525 | c89b39ca9e1f4e888718a6943e834c78 | ae7f2053c7547ba4682c0f896b34799342dd84caa58671112f1ab61feabdee54 |
| Assets/World/Textures/HD/farm_soil/farm_soil_diff_4k.jpg | Albedo | 10943024 | ed49fff9943c4ee6b47fadd911ef95bc | 0f6e1bfcacc7601580fe878eb98fb7c0b21974d9f640cc5dfb37d6b8eefc8ff2 |
| Assets/World/Textures/HD/farm_soil/farm_soil_disp_4k.png | Height | 25500144 | cec85820d4a54bfba9a926ccb2e3d4fe | 061aa5b6c6b2ff4822877d40dcf4cfcf251073ff1a85c48154c35e3113e2fa6e |
| Assets/World/Textures/HD/farm_soil/farm_soil_nor_gl_4k.exr | Normal (OpenGL) | 40463970 | f406298bf84f42218d40040350a5cc20 | bfcb66b640ae93a22cdda9253f5d967fea23fb94e3e708d1498c7dcba65779d0 |
| Assets/World/Textures/HD/farm_soil/farm_soil_rough_4k.exr | Roughness | 3089475 | 14be6f85d16f491585943cb15e8836cd | e999d691427127734825e5c6b6264a58f1714c32772d0a204c5c1cf1860105ef |
| Assets/World/Textures/HD/grass_ground/grass_ground_diff_4k.jpg | Albedo | 15545899 | 64d5f2f8155c4fe393fa6a02e23a7d95 | a8bca0397c9e21d3bd3fe133b7bf912c0a3a0f3ef791d5779cbfcb729db0998a |
| Assets/World/Textures/HD/grass_ground/grass_ground_disp_4k.png | Height | 28608106 | 188a0d9ab9e245cab1deb6e0245722dc | 45388dd604e4a99146f258aaaa06278906172fc21787fe6cc3921faef90393a0 |
| Assets/World/Textures/HD/grass_ground/grass_ground_nor_gl_4k.exr | Normal (OpenGL) | 44622623 | dc1a7f6d48f245e99852963e6322593c | dbceb81129f1c07dd0ed41f2aac7fda2f2e84f5251a488c61138d3cd9813b455 |
| Assets/World/Textures/HD/grass_ground/grass_ground_rough_4k.exr | Roughness | 6164869 | 5cc17e1cee1549c786f03e0b07eb416a | 4e83d100df7e9df50921162e747147d088894dc50f53fb919e63bcd2132cb6b2 |
| Assets/World/Textures/HD/grass_path_2/grass_path_2_disp_4k.png | Height | 21393262 | 107063fbcbba4c22b9925aa7333af001 | ead4974d15d64b0eb7cc391fcf5fbd1fdf8797c084b54cd143f9601c5008630a |
| Assets/World/Textures/HD/grass_path_2/grass_path_2_rough_4k.jpg | Roughness | 4871432 | 1bbb9b27cd704b84a7d4cf30ec97e146 | 792d20f70706cda31256e0a71e2caea936bce5a093d3961d3300edda9746c8e0 |
| Assets/World/Textures/HD/grass_path_2/grass_path_2_nor_gl_4k.exr | Normal (OpenGL) | 21475982 | 67c009aef78c474fa5387eda3329c455 | 7ded3dadadeff8ab28433e46c17ca9d4018b7f7cb636ebec2106da4213a436e7 |
| Assets/World/Textures/HD/grass_path_2/grass_path_2_diff_4k.jpg | Albedo | 9931730 | c1b68244c01e40bbb2d6ed6ebc44f593 | 8c813c67796e31b24872d9cc181cc9dd37604ca5324cf09468a662cff48d2d9f |
| Assets/World/Textures/HD/grass_path_3/grass_path_3_disp_4k.png | Height | 27319196 | ac3a497dce2549ff9664a6197aff964c | ded1c457bf1f89c11bf414c133c6f0b5c242ed16cd1e15e8ab80a033da7ff6ff |
| Assets/World/Textures/HD/grass_path_3/grass_path_3_diff_4k.jpg | Albedo | 9448463 | 13c619b9cc5a4fe181ae0964b424f33e | 6841fada2dcc80350abfc9b67bf46d064f81191ba9106c950950bd9b23f749db |
| Assets/World/Textures/HD/grass_path_3/grass_path_3_nor_gl_4k.exr | Normal (OpenGL) | 20874103 | 320dea91b8a94958ad11f5be11fa1727 | cb462213f84c97fd68fdd9a5396a439a330d3ba43e2b2737123d7ab2af5ed5bc |
| Assets/World/Textures/HD/grass_path_3/grass_path_3_rough_4k.jpg | Roughness | 8336889 | fca4c533b0c345659c251c7ada053968 | 46b8c9707fe3e20a787223c4deb56f8c0236175d9d4d828db86b8fd8e4623063 |
| Assets/World/Textures/HD/hessian_230/hessian_230_anisotropy_rotation_4k.png | Anisotropy rotation | 28067330 | 9adaced9bc194ae09572c40c18d975f9 | 8c6375831dd56308b0490b88f94f855f1dd5b276a9b7e7e9006e8ee1661de5d7 |
| Assets/World/Textures/HD/hessian_230/hessian_230_anisotropy_strength_4k.png | Anisotropy strength | 32199725 | 7a7772978e6a40d38d46b7856d12bd3c | 80e2af3ef19b286144b6d26c14f5049c010a3bc1848712fd9f537c46d69461a0 |
| Assets/World/Textures/HD/hessian_230/hessian_230_diff_4k.jpg | Albedo | 12751557 | 9757e22a7eae4016929ed065b89c840c | adda66f9ab06564da5973410e2a8a4816dfd97f7cecab746de95983562eccbd4 |
| Assets/World/Textures/HD/hessian_230/hessian_230_disp_4k.png | Height | 23643374 | 7863c1dcf26e45859dcc90caeb235d25 | 009bb2ee28279e5de6048e4fd1f75e575aa48355c0901c794957723b7b85f23d |
| Assets/World/Textures/HD/hessian_230/hessian_230_mask_4k.png | Mask | 33548054 | 0605db26b69f461e994928ec37d916e1 | 993e58cb21b099fbd8921170cfdbce8239d1ac700c42cd08e110d2177bd7284b |
| Assets/World/Textures/HD/hessian_230/hessian_230_metal_4k.exr | Metallic | 24697236 | 6ee2ab4f2ed8409d86a24ce9e54258b7 | 9128cf41fdf2d9544a8c33ece2aa5fe9d759e0d20bd016bf92f9844169951725 |
| Assets/World/Textures/HD/hessian_230/hessian_230_nor_gl_4k.exr | Normal (OpenGL) | 25593198 | f4fcd1c56de344f2bced18774f700009 | 7a2444d501ec15c323a7fe2d29fc7bafb7b36e4cbc8f525849652d5ba0f73e22 |
| Assets/World/Textures/HD/hessian_230/hessian_230_rough_4k.exr | Roughness | 20930444 | 952f577fd0f54014b1338903205600f8 | 13f397d8460866083dd3f4713bb865c87ce4623d925fe0c1e79d469192a62cc4 |
| Assets/World/Textures/HD/hessian_230/hessian_230_spec_ior_4k.png | Specular IOR | 30639339 | fba5b08c13ef4028b95787e90e348dc8 | 1898b31bf9c72516147b37336d169e65e76129ff5d03d307c7cedfdce54f7286 |
| Assets/World/Textures/HD/leaf_scattered_gravel/leaf_scattered_gravel_diff_4k.jpg | Albedo | 13496634 | 38ce2e88860c4be8a7821edf8faa62c7 | 009b4d1d178e00e9b341c5f3b6dd4c3281d912b4c0d519a1f822a9623aa495b4 |
| Assets/World/Textures/HD/leaf_scattered_gravel/leaf_scattered_gravel_disp_4k.png | Height | 25228625 | 8b348ff9e24448799e2fd0c92bd01175 | 2730bf270e47e699c512b8837e3b3000eee971560eec79f1d7b827b2a10e4cbd |
| Assets/World/Textures/HD/leaf_scattered_gravel/leaf_scattered_gravel_nor_gl_4k.exr | Normal (OpenGL) | 39338459 | 0236d7a29c774546aee6118190335658 | 28bc199181f36253d34c2abffd48c52caf74c683d1c39aa2ec2a81c6e9d1ea55 |
| Assets/World/Textures/HD/leaf_scattered_gravel/leaf_scattered_gravel_rough_4k.exr | Roughness | 8469293 | 12e68d1970ba4c4d871e886046a0c041 | 84cc5954db2e21f3f5f9eb32c712fcf8a14885e3c7b5cf44b953e687cd7e7729 |
| Assets/World/Textures/HD/leafy_grass/leafy_grass_diff_4k.jpg | Albedo | 18554565 | 291178ff8a4f4243a303372ea17aa83c | 0e57a28949211e2f4a728b094598a4470cce25bc07e138b9bae295f97c5d67f1 |
| Assets/World/Textures/HD/leafy_grass/leafy_grass_rough_4k.exr | Roughness | 9817112 | 025f4a71f444468ba9954283029c03b4 | 7021d63c50fb8c9899dbde72464fa6da5ee2eb70ab855ac4464f0ac0e8610e53 |
| Assets/World/Textures/HD/leafy_grass/leafy_grass_nor_gl_4k.exr | Normal (OpenGL) | 43621902 | 787bd3b13f7c48c39048c770e0d64890 | 1b312055e7ec20f3cc17379cc4f2de86d110ca8014288ad071bd7ae58f7a7285 |
| Assets/World/Textures/HD/leafy_grass/leafy_grass_disp_4k.png | Height | 26063196 | 70162935a4864ac9afd062ec0717f715 | dc9d5fd32f78c18a131cb102a142e2cdf5fd9c7b8307841d14d403217fdb01de |
| Assets/World/Textures/HD/leafy_grass/leafy_grass_mask_4k.png | Mask | 33065271 | 156d5ff02804449d9e45e6115be78876 | 129c0eece4b9ee750beae671a15a1a4d477b2e50c8327336b3f18d30dafd8bc3 |
| Assets/World/Textures/HD/macro_flour/macro_flour_nor_gl_4k.exr | Normal (OpenGL) | 37944148 | 9d14ecb4002441d1908e96efe5b05281 | 7dd5c42e890ec2f28cf954ac542dea4ac1204909b301892cf68d56179b6cb4ca |
| Assets/World/Textures/HD/macro_flour/macro_flour_rough_4k.exr | Roughness | 7411903 | f5b43fd320da47bc9bfa3c6902262da7 | a2b3eb3b68ec6f1f3974308dff973f1e53a5c493180d028fa5a1aa65be08eae6 |
| Assets/World/Textures/HD/macro_flour/macro_flour_diff_4k.jpg | Albedo | 10909160 | bc89db9e21a84926be5d8e441aa8b685 | 9381bc5ab788c79d9b1161a869eb832a6b6cbb947a09a8ac830fdc138e03f68e |
| Assets/World/Textures/HD/macro_flour/macro_flour_disp_4k.png | Height | 27198202 | a476021d1d564011a5e2bcb14251ebdf | a1f5bbfee580d237acc25c7d12692556a3d3026323807268e2f079e4e00e1e6e |
| Assets/World/Textures/HD/multicolored_pebble_floor/multicolored_pebble_floor_diff_4k.jpg | Albedo | 12621516 | 73ad69b420ec45ab9e0be6b5ba9152ad | 33135dfafcb8a37e9642803370330aedf9ccf8a458fbae4eb2e22ff5411b4f4b |
| Assets/World/Textures/HD/multicolored_pebble_floor/multicolored_pebble_floor_disp_4k.png | Height | 25194226 | 143234da957a4405a1b763deba91937e | ebd56b34a2fd628cb37888820e2261838360fb1425f8a0d587659586b81dfd32 |
| Assets/World/Textures/HD/multicolored_pebble_floor/multicolored_pebble_floor_nor_gl_4k.exr | Normal (OpenGL) | 30535514 | cb15e5cdb1784a088248605f1751021b | 83ef62ebb450c6025e2746dae3b8f68adc2926ef37e2b2da1fd5edfa17acc899 |
| Assets/World/Textures/HD/multicolored_pebble_floor/multicolored_pebble_floor_rough_4k.exr | Roughness | 6087682 | 0c26f272c8734371b1d15f4a736702ea | 83735de516b466f07d6565fe76df1971e270d97d3a2eb5a5ebeeeff1ccc08d92 |
| Assets/World/Textures/HD/reed_roof_03/reed_roof_03_disp_4k.png | Height | 28150660 | 84eb17a7484848c28fd0e7a31bf103d5 | add9f0b05516de13d54d537a0d39359a670822331a7340a8f25c0fee3ec7a04c |
| Assets/World/Textures/HD/reed_roof_03/reed_roof_03_rough_4k.jpg | Roughness | 5586432 | 3cbf7cd8a9f44ecda68f737876a8f5a5 | e1851fc1d5c008a90e41dad1455907b743a5457c403221be7e46157ca34e2352 |
| Assets/World/Textures/HD/reed_roof_03/reed_roof_03_nor_gl_4k.exr | Normal (OpenGL) | 35577225 | 57e08c54b4934c5bab21e886cc5d1f31 | 8268418066a766cb877afb434d2b119259b181c668a1ec50c64573bf5a8cdc40 |
| Assets/World/Textures/HD/reed_roof_03/reed_roof_03_diff_4k.jpg | Albedo | 8847286 | a9e7959489e84a4dbc1e02a477e37916 | f1b7c92b04d53d1a1d3c61652516643289350863fc9efdf38b763ae304b3e779 |
| Assets/World/Textures/HD/reed_roof_04/reed_roof_04_rough_4k.jpg | Roughness | 3780718 | 67ee7b440dac4100936974ad72c1d285 | 0c1a664beaf43c8049184fd1beb4425ff1785937aaac0e0d943288be1ca58185 |
| Assets/World/Textures/HD/reed_roof_04/reed_roof_04_nor_gl_4k.exr | Normal (OpenGL) | 32866532 | ecf71140594948dcb191cdbca04a1d6f | 06b344e7958ea7cc3644200169102ac0dbac34282d515550070df70832d76f10 |
| Assets/World/Textures/HD/reed_roof_04/reed_roof_04_disp_4k.png | Height | 28261933 | 27ea8150730c41b58c0f995e84b5621f | da3b7bf3bb2525af4621d58096c56a3454af0027161135758aa61d4ec83347f9 |
| Assets/World/Textures/HD/reed_roof_04/reed_roof_04_diff_4k.jpg | Albedo | 8108393 | fef64bd2a3574e5bbba378632893718f | e0be179847b8c511866d6322bf63368bb87816feefd6b28beab77048e9341082 |
| Assets/World/Textures/HD/rock_wall_13/rock_wall_13_diff_4k.jpg | Albedo | 11929003 | d2ea8770a9a24437a9e069721a686f03 | 71a5835d0c9cfb1a6fbad71c76cdc57452b832a95c12d6e0d13e8f3aa4aaadcd |
| Assets/World/Textures/HD/rock_wall_13/rock_wall_13_disp_4k.png | Height | 22543566 | 3f97d81c41174df6bf2d5c5b0ba41e0e | 5654bbd088bef48867fbdf3c079ca98cb800f369d4ef5de245df7149cfec99aa |
| Assets/World/Textures/HD/rock_wall_13/rock_wall_13_nor_gl_4k.exr | Normal (OpenGL) | 28524117 | f97f2476aec34271823912afebf96bb5 | b8e1563bd1ba6fcb4dc4ae44f7e5fdca169846e86ee0a4524ab8d20f58389317 |
| Assets/World/Textures/HD/rock_wall_13/rock_wall_13_rough_4k.exr | Roughness | 6571941 | 995f0c091d534670a8d60fa07b8858ce | 7c7ae30c3b3f27fe8340d7c4d2a9e7a5526f615ed8d3de4937604dd2b143c770 |
| Assets/World/Textures/HD/rock_wall_16/rock_wall_16_diff_4k.jpg | Albedo | 10748540 | 7945fe0bc17c45b1965d2e015293d847 | 60aaf7974ba835bd13e4ee4d6a45258767a86ddaaf6e7b1ac0784d744388803b |
| Assets/World/Textures/HD/rock_wall_16/rock_wall_16_disp_4k.png | Height | 23376514 | 2eedd1859dc6478ea83dc7d1d82cb5c1 | d0c6353ec4d4b5f88173a7911f5c93f41aac5c6cc6828f8e7a060be3e52bd613 |
| Assets/World/Textures/HD/rock_wall_16/rock_wall_16_nor_gl_4k.exr | Normal (OpenGL) | 30282134 | 02d4921deaa74189b3da59473152917d | 3bc0783bc636f3578f23eb7b4c723ea09c4d4db18967791b04691a1fc5f56031 |
| Assets/World/Textures/HD/rock_wall_16/rock_wall_16_rough_4k.exr | Roughness | 6378593 | a1c61adc78154376a053bc6e175c57a6 | 52415074611c5c4f39b631b3f692fb06c19ec1009e8c0cdc94e742da39c75096 |
| Assets/World/Textures/HD/rock_wall_17/rock_wall_17_diff_4k.jpg | Albedo | 13007714 | 59f6c44565df4fdaa2e6089f521bdd23 | 577e7ccfedbc57e3cb1f7b3a378ba478efc5b834923ab847126e01ef9df2a10b |
| Assets/World/Textures/HD/rock_wall_17/rock_wall_17_disp_4k.png | Height | 18239271 | 739844fdf28c421fa0c5f771fd462085 | e9ce1b0430480b59a825f69fd20c1ed015fdea9b4b1c959c1c8543ad03f5a027 |
| Assets/World/Textures/HD/rock_wall_17/rock_wall_17_nor_gl_4k.exr | Normal (OpenGL) | 35819129 | 56872702e494419db481483d7b98991b | fd7bbd179d3e5bfb6d20dea85cc7a5ec715360207debbbb9398d2809a4646230 |
| Assets/World/Textures/HD/rock_wall_17/rock_wall_17_rough_4k.exr | Roughness | 8608687 | 5280ee2ae165462897e75186b4ad08c3 | 899bd72dfb44c8c3ce43c0fd941c9cde76075da6785ce84e5996c03aff89f21b |
| Assets/World/Textures/HD/rocks_ground_02/rocks_ground_02_height_4k.png | Height | 31222832 | ac775554cee04e5aa76fda6ffa2ba0e7 | be160b75da88eabac4c25964f7d78c3a29b42d4f2ada9154f5ec37d54fe1eecf |
| Assets/World/Textures/HD/rocks_ground_02/rocks_ground_02_nor_gl_4k.exr | Normal (OpenGL) | 35898033 | 68a8813aad8549d7b85072b4661e22cf | 62210fc7e2037e4ef9577106fc9cf098aee81b701d13e96be9acfd21b46e8c9d |
| Assets/World/Textures/HD/rocks_ground_02/rocks_ground_02_col_4k.jpg | Albedo | 10480633 | a6e529068a3948498cc65ab7ed5c9af1 | b48c2f6429795667fc33bc4777260d469d5131541b1e68aa2a33dc550c5e966e |
| Assets/World/Textures/HD/rocks_ground_02/rocks_ground_02_rough_4k.jpg | Roughness | 6131738 | a27f87856f204fd6bd15ae9b56a09508 | 166e90f0f170d37c8b69214d9c1cea4242d4aaf89fc2f4f28bc44e4a98b72e11 |
| Assets/World/Textures/HD/rocky_terrain_02/rocky_terrain_02_nor_gl_4k.exr | Normal (OpenGL) | 33363987 | 0039b781e69b401990240e962108ae9a | 4e02c2d66c4ee751387a918933e686cebee272f6f6075956e37dad29d83a5381 |
| Assets/World/Textures/HD/rocky_terrain_02/rocky_terrain_02_spec_4k.png | Specular | 27501269 | 8cc6a9d47032418eaf99d4ad0d7021d1 | eca197b79bb674218c50c647b4ee15861a4ae2a224e2d9cc4dc5ef4a6ba20134 |
| Assets/World/Textures/HD/rocky_terrain_02/rocky_terrain_02_disp_4k.png | Height | 22508159 | af7ca79771dd41759e500e0b0713ca29 | 9d56131756f6b127ce0b01dae357c76dc240de1c00daf7a8741ef1ea72cc11d1 |
| Assets/World/Textures/HD/rocky_terrain_02/rocky_terrain_02_diff_4k.jpg | Albedo | 11328906 | a6437e7b0d184b18a7d49a2020aef469 | ec7fe2042bb87958739b7f78a7678b29a44d33bfb5496cb22c5b1c68a089e6e8 |
| Assets/World/Textures/HD/rocky_terrain_02/rocky_terrain_02_rough_4k.exr | Roughness | 4667354 | b88bf00b237749a8bb3043b1b2b34639 | 81b038d19dd4e30bc38a92a8a97a747de147a9c4c331a5967156c80fe7a3e73f |
| Assets/World/Textures/HD/rustic_stone_wall_02/rustic_stone_wall_02_nor_gl_4k.exr | Normal (OpenGL) | 36491177 | be6b378f35c74dbbbbe16c1df17d13e3 | 8e3e6c3de2c253c336adeb4cad2d77cb5d94b2e35e67b8c416b400983ebdc487 |
| Assets/World/Textures/HD/rustic_stone_wall_02/rustic_stone_wall_02_rough_4k.exr | Roughness | 14034151 | 18ec525cdc7041369344884635dc2a93 | 52c8de71eb5a23c769c492d05e9883e4046e7599aeb83172957906b96f4ea0ea |
| Assets/World/Textures/HD/rustic_stone_wall_02/rustic_stone_wall_02_diff_4k.jpg | Albedo | 10668695 | 9e5c2912ffaa448cbd519bfba2eed61b | 6af530fedc6374f2c2bf56aac4a8f406568056c529c0c214d1dc847dee6da162 |
| Assets/World/Textures/HD/rustic_stone_wall_02/rustic_stone_wall_02_disp_4k.png | Height | 23477639 | a97e9f09720849db93c3ff3084e40256 | df2ae2a5580c3a758a9ba90cc192ae22dcc7657655ac3c3a42d42aba2f7e6c17 |
| Assets/World/Textures/HD/sparse_grass/sparse_grass_disp_4k.png | Height | 26981049 | 23ec384992204152b386f24721eaa913 | b4a020bad4a467476e5e7168d9d21944615f8304f1f7e9a9c78196feb94d6195 |
| Assets/World/Textures/HD/sparse_grass/sparse_grass_mask_4k.png | Mask | 19682305 | e2a8d310bdb346a68872507adf465beb | 3bb46681c9e8779360ba0b09a0d6768ff4d6a2e0394cf58ed4471b48e1457614 |
| Assets/World/Textures/HD/sparse_grass/sparse_grass_nor_gl_4k.exr | Normal (OpenGL) | 41034963 | 4c94ac33d9df4c6896bbd62a6aed65c4 | c0d4434d5341ef7dd53f8cfa6fa564824a0704a705b9e6c3cfb5d0a07b32b028 |
| Assets/World/Textures/HD/sparse_grass/sparse_grass_diff_4k.jpg | Albedo | 13803613 | ab7f818be3194ab89511b6b71506acae | 115cdde3b995d91024859533585c2472d512679a47089d9dc17aaaa8c202f1a7 |
| Assets/World/Textures/HD/sparse_grass/sparse_grass_rough_4k.exr | Roughness | 5384185 | c0bfbfa3bff64361a6900e94d01e1fc9 | 770bbd4e95ec94ad81db01b5c1653cb2f65c4af2338b85374db62c4eb4c3b87f |
| Assets/World/Textures/HD/thatch_roof_angled/thatch_roof_angled_diff_4k.jpg | Albedo | 10863647 | 541847a2929d452699dbaecc36ec035b | 9d7eaf754a24da9b783ff77c0e091aa20e419a9bbfbc892a60a69beb6b6b3c73 |
| Assets/World/Textures/HD/thatch_roof_angled/thatch_roof_angled_rough_4k.exr | Roughness | 16525336 | 6bcfdd3cada9489381a15c02cc7d83fc | aff8a0ce66b43d322fd53ff956b810a6a01399f84c730590a7995adfcbd4913b |
| Assets/World/Textures/HD/thatch_roof_angled/thatch_roof_angled_disp_4k.png | Height | 23517170 | e907af024d2c4e78817ef25572f31ce7 | c5727a73bb38f37844a4a0857e24b3e52f3d90b2516cf068d3facd5be2a2c230 |
| Assets/World/Textures/HD/thatch_roof_angled/thatch_roof_angled_nor_gl_4k.exr | Normal (OpenGL) | 35951474 | 324a61e8dc5e4834a058b3e77e5c7af5 | 3b1ad5dc3c4b940c9c1584701e6bd0fca0597893b58b4671725263c7fa5c00a3 |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_anisotropy_rotation_4k.png | Anisotropy rotation | 31345243 | e4c9c0c8e7b640edafd4b4f17481e7a2 | cc2b322367ba71349f4914646e0598daf2f0b21869eafffe89c5eb611a1f9232 |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_anisotropy_strength_4k.png | Anisotropy strength | 31760517 | 125d4c24719c4e929f7291463495f572 | 712b619b61336aff48038ab1d42aba7b87603c48314df01f29a31cce44280095 |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_diff_4k.jpg | Albedo | 13005232 | 589e59fa74bc4fd7b16d313f338055b8 | c186d0c369aef2204be81f5eb8c9ca8b271d7480f65bb53785ed484647dfa7c6 |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_disp_4k.png | Height | 21978632 | 1f368bc2b4b44cc7a0a3dc4e71dd2d72 | 8dea833b83ab15e24be53681ed1dd202538f6ef41a5377b3414e1c5b3c657d8f |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_metal_4k.exr | Metallic | 15334721 | 721b3352bcd54324a25afa03c48dfa01 | be61b98d5edd963645ec3470e2d6074dbbfd486d3ad0f33f5215e4103c672bad |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_nor_gl_4k.exr | Normal (OpenGL) | 18289019 | 42c53fc720fd4e16ab7f08ec14755e9a | 55a5da853bc4c085f8af0cea2473ff02f6b555c4a3900564c304cf6e09a01f43 |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_rough_4k.exr | Roughness | 13517063 | 9daa5a9b82424553ac1173d8a982eebb | aee1fced0c17503b2ea956c397edd21c90040130fc7f3c7e1068df1efdcaedd1 |
| Assets/World/Textures/HD/velour_velvet/velour_velvet_spec_ior_4k.png | Specular IOR | 29245881 | 37b0d83b651a417197c35e3d9d8c340f | ddc7ed1163973629e26363601ab4ed80688008bcd6bcc52a168c381fc9bd36b6 |

## Source archives

- aerial_rocks_02_4k.blend.zip
- brown_leather_4k.blend.zip
- cobblestone_floor_09_4k.blend.zip
- curly_teddy_checkered_4k.blend.zip
- dark_rock_02_4k.blend.zip
- dark_rock_4k.blend.zip
- dry_river_pebbles_4k.blend.zip
- fabric_pattern_07_4k.blend.zip
- farm_furrows_4k.blend.zip
- farm_soil_4k.blend.zip
- grass_ground_4k.blend.zip
- grass_path_2_4k.blend.zip
- grass_path_3_4k.blend.zip
- hessian_230_4k.blend.zip
- leaf_scattered_gravel_4k.blend.zip
- leafy_grass_4k.blend.zip
- macro_flour_4k.blend.zip
- multicolored_pebble_floor_4k.blend.zip
- reed_roof_03_4k.blend.zip
- reed_roof_04_4k.blend.zip
- rock_wall_13_4k.blend.zip
- rock_wall_16_4k.blend.zip
- rock_wall_17_4k.blend.zip
- rocks_ground_02_4k.blend.zip
- rocky_terrain_02_4k.blend.zip
- rustic_stone_wall_02_4k.blend.zip
- sparse_grass_4k.blend.zip
- thatch_roof_angled_4k.blend.zip
- velour_velvet_4k.blend.zip
