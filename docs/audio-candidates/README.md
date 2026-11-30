# 对局音乐候选

`flowerbed-fields-loop-26s.ogg` 截取自 Zane Little Music 的 [Flowerbed Fields [Loop]](https://opengameart.org/content/flowerbed-fields-loop)；来源页面标注 CC0。它是 8-bit 风格候选，不是用户提出的热门曲目，也没有经过真人试听或抖音手机验收。候选暂不进入默认游戏。

原始 `flowerbed_fields.ogg` 的 SHA-256 为 `99607b996cc43c1891afcbf7c2c8d8aad1009266cea358d4753e3c50b1332d36`。先以 FFmpeg 解码为 22050 Hz 单声道 PCM，从 2.494 秒开始取 26.483 秒；将末尾 0.1 秒线性淡入原片段开头的 0.1 秒，并将循环起点移至原片段 0.1 秒处。最后用 `ffmpeg -i loop.wav -c:a libvorbis -b:a 40k output.ogg` 编码；输出约 26.38 秒、149,265 字节，SHA-256 为 `541673c3e20218add8e46a52c20946a644ef0ec091ea0812dc76428aa02ca713`。可用 `python3 scripts/create-music-candidate.py <原始 Ogg> <新输出 Ogg>` 复现；Ogg 容器序列号可能变化，在本机相同 FFmpeg 版本下解码出的 16 位 PCM SHA-256 为 `65be932b05680a6a285c457e1df1301c0032d21b47dbae976c7d1a2a238b81e3`。片段位置按波形重复特征选取，不代表乐句选择已获认可。与编码前的单声道 PCM 比较，FFmpeg 解码后的候选线性幅度比约 1.00、相关系数约 0.985，循环起终点采样差为 5（16 位整数）。这些仅是采样指标；有损编码、音乐衔接、循环接缝和实际混音仍需试听。

使用 `scripts/build-douyin-preview.py --candidate-battle-music` 或 `scripts/build-unity-isolated.py webgl --offline-practice --candidate-battle-music` 在隔离试玩构建中替换对局曲，其他必要参数仍须提供；源 Unity 工程和默认构建不变。抖音构建清单记录候选标识与暂存工程哈希，导出／上传体积由 Unity 和平台工具重新编码后的结果决定。
