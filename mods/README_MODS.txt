=== mods/ 开放模组目录（支持热重载）===
每个模组放在独立子目录 mods/<mod_id>/ 下，可按需包含：
- mod.json       模组元信息与启停配置
- scripts/       模组 EraScript 脚本（.ers / .erk）
- data/          模组角色 .erc 与 monster_genders.json 覆写
- localization/  模组多语种翻译（散文件或 .zip 语言包，自动覆盖基础词条）
- package/       模组 .pck 资源包
- voxels/        模组 MagicaVoxel .vox 体素模型（开放世界自动载入）
