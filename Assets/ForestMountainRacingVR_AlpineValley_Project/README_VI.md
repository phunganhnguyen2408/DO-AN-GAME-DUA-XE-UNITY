# FOREST MOUNTAIN RACING VR — ALPINE VALLEY PROJECT

**Unity target:** 6000.6.6f1  
**Muc tieu hinh anh:** canh quan Alpine Valley theo anh mau moi: nui Alps o hau canh, rung thong day, thung lung va lang nha go, duong dua cua chu U o tien canh, khan dai, nang vang chieu va suong xa.

## Mo project

1. Giai nen `ForestMountainRacingVR_AlpineValley_Project.zip` vao mot thu muc tren may.
2. Mo Unity Hub > Add > Add project from disk.
3. Chon thu muc `ForestMountainRacingVR_AlpineValley_Project`.
4. Mo bang Unity 6000.6.6f1.
5. Lan dau mo, Unity se hoi co tao Scene Alpine Valley khong. Chon **Tao Scene ngay**.
6. Neu khong thay hop thoai, vao `Tools > Forest Mountain Racing > Build Alpine Valley Reference Scene`.
7. Scene duoc tao tai `Assets/ForestMountainRacing/Scenes/AlpineValley_RacingCircuit.unity`.
8. Bam Play de xem camera tong quan tren may tinh.

## Noi dung da co trong ZIP

- Scene Builder C# tao terrain, cac dinh nui xa, duong dua lien tuc dang cua chu U, vach kerb do/trang, barrier, lang nha Alpine, khan dai, rung va camera aerial.
- 6 texture albedo procedural PNG da tao va dong goi: asphalt, grass, rock, wood, roof tile va roughness.
- Terrain duoc gan 3 TerrainLayer (grass/dirt/rock) va phan bo theo do cao/do doc.
- Import assistant: `Tools > Forest Mountain Racing > Import CC0 Asset Folder...` de copy FBX/OBJ va texture da tai ve vao project.
- README va danh sach nguon asset CC0.

## Them model 3D CC0 that

1. Mo `Assets/ForestMountainRacing/Documentation/ASSET_SOURCES.md`.
2. Tai model cay thong FBX va texture tu Nature Tree Conifer Kit (CC0).
3. Giai nen vao mot thu muc tren may.
4. Trong Unity chon `Tools > Forest Mountain Racing > Import CC0 Asset Folder...`.
5. Chon thu muc vua giai nen. Cac FBX/texture se duoc copy vao `Assets/ForestMountainRacing/ExternalAssets/Imported`.
6. Build lai Scene. Neu ten FBX co `tree`, `pine`, `conifer`, `spruce` hoac `fir`, builder se uu tien su dung model cay that.

GLB can glTFast hoac chuyen sang FBX bang Blender. Khong tai asset co phi; cac nguon trong danh sach duoc chon theo thong tin CC0 tren trang nguon.

## Gioi han can biet truoc

- ZIP nay la project scaffold co Scene Builder, khong phai ban game photorealistic AAA hoan chinh.
- Cac model 3D ben thu ba (cay, nha, nui, da) chua duoc nhung vao ZIP vi moi truong tao file khong truy cap truc tiep duoc tep tai tu cac trang asset. Ban can tai model CC0 va import theo muc tren.
- Neu chua import cay that, builder dung mesh cay procedural tam; nha lang, khan dai, xe dich vu va nui xa cung con mot so thanh phan procedural.
- Chua co XR Origin/OpenXR package hay cau hinh Android/Quest trong project scaffold. Scene hien tai co camera aerial de xem tren desktop; can them XR Plug-in Management + OpenXR + XR Interaction Toolkit va cau hinh Quest trong Unity truoc khi build VR.
- Chua duoc chay bang Unity Editor trong moi truong tao file nay, nen chua the xac nhan compile, render hay FPS thuc te. Neu Unity Console bao loi, gui anh Console de xu ly.
- Muc tieu 90% la muc tieu thiet ke, khong phai ket qua da duoc do dem. Can asset that va kiem thu Unity/Quest de danh gia.

## Cau truc

```text
Assets/ForestMountainRacing/
  Editor/       Scene Builder + import assistant
  Scripts/      Desktop camera + vehicle waypoint sample
  Materials/    Material assets tao boi Unity sau khi Build Scene
  Textures/     Generated albedo PNG
  Terrain/      TerrainData + TerrainLayers tao boi Unity
  Prefabs/      Prefab tao boi Unity
  ExternalAssets/Imported/  FBX/OBJ/texture ban import
  Documentation/ASSET_SOURCES.md
Packages/manifest.json
ProjectSettings/ProjectVersion.txt
```

## Phim tat dieu khien camera desktop

- WASD / mui ten: di chuyen
- Chuot phai + keo: xoay camera
- Shift: tang toc
- Q/E: ha/nang camera

## Quan trong

Hay sao luu project cu truoc khi thay the bat ky thu gi. ZIP nay la mot project rieng de mo bang Unity Hub; khong chen vao project cu cua ban.
