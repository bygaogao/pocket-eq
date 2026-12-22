# Pocket EQ 皮肤规范 v1

复制 Iris.skin 到程序旁的 Skins 文件夹，修改文件名和 Name。保存为 UTF-8，重新进入「外观与皮肤」即可选用。无需重启。

每行是一个 Key=Value，分号开头的行会被忽略。文件上限 8 KB，最多读取 24 个外部皮肤。请使用纯文本。皮肤只参与颜色、字体和尺寸设置。

| 设置 | 含义 |
|---|---|
| Version | 固定为 1 |
| Name | 1–15 个字符，避免与内置主题重名 |
| Canvas / Surface / Header | 窗口底色、卡片背景、标题栏 |
| Text / Secondary / Muted | 标题、正文、辅助文字 |
| Border / Line | 外框、分隔与图表线 |
| Pale / Hover | 次级按钮和输入框底色、悬停底色 |
| Accent / OnAccent | 选中行、主按钮及其文字 |
| Warn / Sun / Track | 提醒、主题图标、开关关闭时的轨道 |
| WindowRadius / CardRadius / RowRadius | 窗口、卡片、选项圆角，整数 0–24 |
| FontFamily | 本机字体名称，1–48 个字符 |
| FontSize | 档位字号，整数 12–16 |
| RowHeight | 标准模式档位行高，整数 40–52 |

颜色格式为 #RRGGBB。正文和常用背景的最低对比度为 4.5，强调色、提示和选中态文字为 3。无法读取的皮肤会被跳过，缺失的当前皮肤回退到浅色。

验收时分别查看标准模式、迷你模式、托盘、断开状态、长名称、分享卡片与二维码。二维码保留白底，以便在不同配色下扫描。
