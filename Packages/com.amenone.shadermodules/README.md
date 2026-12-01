# Shader Modules

Unity のシェーダーから `#include` して使う、HLSL の関数の集まりです。ノイズ、イージング、uv の変換、2D のフラクタル、ゼリージュ（タイルの模様）が入っています。

## 入っている物

すべて `Shaders/` の下にあります。各ファイルに include ガードがあるので、何度 include しても構いません。

| ファイル | 中身 |
|---|---|
| `noise.cginc` | 乱数（`hash22`、`hash23`、`random`）、値ノイズと fbm（`noise`、`fbm`）、simplex noise（`simplex_noise`、値と勾配を返す `simplex_noise_deriv`）と、それを重ねた `turbulence`・`ridge`。voronoi 系（`voronoi`、`cellular`、`voronoi_normalized`、`voronoi_blur` と、それぞれの `fbm_` 版）、`curl_noise`、`domain_warp` |
| `ease.cginc` | イージング。`ease_in_sine` から `ease_in_out_bounce` までの in / out / in_out と、冪乗で鋭さを変える `ease_in(t, power)`・`ease_out`・`ease_in_out`・`ease_out_in` |
| `transpose.cginc` | uv の変換（`uv_to_polar` / `polar_to_uv`、`scale`、`rotate`、`spiral`）。uv は [0,1]、中心は (0.5, 0.5)。ベクトルの角度を返す `vector_angle`（ゼロベクトルでは 0） |
| `time.cginc` | `_Time` を使う時間の補助（`get_framed_time`、`oscillate_by_time`、`cycle_by_time`） |
| `fractal.cginc` | 2D のフラクタルと折りたたみ（`fold_kaleidoscope`、`fractal_kifs`、`fractal_sierpinski_triangle`、`fractal_koch_snowflake`、`fractal_box_fold`、`fractal_apollonian`、`fractal_kali` など）とらせん座標（`log_spiral_coord`、`golden_spiral_coord`）。そのまま色を返す `fractal_*_color` と推奨値の `fractal_*_default_style()`、無限に拡大し続ける `fractal_zoom_*_color` もある。`time.cginc` と `transpose.cginc` を include する。2.0.0 で `fractal_apollonian` の実装を替えた（下の「前の置き場所から移る時」） |
| `zellige.cginc` | ゼリージュ（8 芒星と Hankin 線のタイル）の `zellige_pattern`、`zellige_color`、`zellige_distance`。`fractal.cginc` を include する |

- `time.cginc`・`fractal.cginc`・`zellige.cginc` は `_Time` を使います。先に `UnityCG.cginc`（Built-in）か URP の `Core.hlsl` を include してください。`noise.cginc`・`ease.cginc`・`transpose.cginc` は他に何も要らないので、compute shader でも使えます
- `fwidth` や `ddx` / `ddy` を使う関数は、フラグメントシェーダー専用です（関数の上のコメントに書いてあります）
- 関数名に接頭辞がありません。同じ名前（`noise`、`random`、`rotate`、`mod289` など）を持つ別のライブラリと一緒に include するとぶつかります

### 引数の範囲

HLSL で結果が決まらない入力（`pow` の負の底、`sqrt` の負の値、`atan2(0, 0)`、0 での割り算）にならないよう、範囲の外の値は次のように扱います。

- `ease_*` の `t` は [0,1] です。外の値を渡しても NaN にはなりませんが、`ease_in(t, power)`・`ease_out`・`ease_in_out` は、冪乗の底が負になる所を 0 として計算します。`power` は 0 より大きい値にしてください（底が 0 で `power` が 0 だと `pow(0, 0)` になり、結果が決まりません）
- `ridge` の `edgePow` は 1 以上です
- `voronoi_blur` の `blur` は [0,1] に丸めます（負は 0、1 より上は 1 と同じ）
- `uv_to_polar` は中心 (0.5, 0.5) で角度 0 を返します。`fold_kaleidoscope`・`log_spiral_coord`・`double_spiral_coord` も、角度を測る点そのものでは角度 0 として扱います
- `log_spiral_coord`・`double_spiral_coord` の `growthPerQuarterTurn` は 0 より大きく、1 以外の値です。1 の時も NaN にはなりませんが、らせんにはなりません。0 以下は、とても小さい正の値として扱います
- `zoom_loop_scale`・`zoom_loop` の `zoomPerLoop` は 0 より大きい値です。0 以下は、とても小さい正の値として扱います
- `fold_kaleidoscope` の `segmentCount`、`fractal_kifs`・`fractal_kifs_rings` の `scale`、`get_framed_time` の `frameInterval`、`cycle_by_time` の `period`、`fractal_zoom_*` の `secondsPerLoop` は 0 にしないでください。0 の時は符号を保ったまま小さい値（`segmentCount` は 1e-3、`period` などは 1e-6）に置き換えるので、NaN にはなりません
- `*_default_style()` の欄で、2 つの値の間をなめらかにつなぐ物（`divergedFadeStart` と `divergedFadeEnd`、`centerFadeInnerRadius` と `centerFadeOuterRadius` など）は、2 つが等しい時は段差になります。逆順に入れると、逆向きにつなぎます
- `fractal_kifs`・`fractal_kifs_rings` は 16 回、`fractal_sierpinski_triangle` は 10 回、`fractal_koch_snowflake` と `fractal_sierpinski_carpet` は 6 回より多く反復しません（関数の上のコメントの上限）

## 入れ方

Package Manager の「Add package from git URL」に次を入れます。

```
https://github.com/amenonegames/AmenoneExtension.git?path=/Packages/com.amenone.shadermodules#shadermodules/3.0.0
```

### 前の置き場所から移る時

別のリポジトリの `https://github.com/amenonegames/ShaderModules.git?path=/Packages/Mods` で入れていた時は、`Packages/manifest.json` の URL を上の物に替えるだけで構いません。パッケージ名（`com.amenone.shadermodules`）も `.meta` の GUID も同じなので、`#include` のパスもアセットからの参照も切れません。

ただし 2.0.0 では、`fractal.cginc` の次の 2 点が 1.0.x と違います。どちらも、出どころを確かめられなかったための変更です。

- `fractal_glow_rings`、`fractal_glow_rings_color`（全オーバーロード）、`FRACTAL_GLOW_RINGS_*` の定数を外しました。使っていたシェーダーはコンパイルが止まります
- `fractal_apollonian` の実装を書き直しました。名前と引数、戻り値の .y（原点への最小距離の 2 乗）の意味は同じです。戻り値の .x は、単位円と座標軸までの距離の見積もりに変わりました（測る相手が前と違います）。絵も変わります。`fractal_apollonian_color` と推奨値（`fractal_apollonian_default_style()`）も合わせて変わりました

1.0.x ではサンプルがパッケージの中にありました。2.0.0 では `Samples~` に移したので、サンプルのマテリアルやシーンを使っていた時は、Package Manager の Samples から取り込み直してください。取り込んだ物は前と同じ GUID を持つので、参照はつながり直します。

### 2.1.x から上げる時

3.0.0 では `blur.cginc`（`blur_downsample_box4`、`blur_downsample_center5`、`blur_upsample`、`blur_gaussian5`、`blur_gaussian9`）と Blur Sample を外しました。`blur.cginc` を include していたシェーダーは、コンパイルが止まります。使い続ける時は、URL のタグを `shadermodules/2.1.1` に固定するか、2.1.1 の `blur.cginc` を自分のプロジェクトへ写してください。取り込み済みの Blur Sample は、`blur.cginc` を include しているので、同じく動かなくなります。

## 使い方

```hlsl
#include "UnityCG.cginc" // URP なら "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.amenone.shadermodules/Shaders/noise.cginc"
#include "Packages/com.amenone.shadermodules/Shaders/fractal.cginc"

float4 frag(v2f_img i) : SV_Target
{
    float2 p = i.uv * 2.0 - 1.0;
    float n = simplex_noise(i.uv * 4.0) * 0.5 + 0.5;
    return float4(fractal_kifs_color(p) * n, 1.0);
}
```

`fractal_*_color` と `zellige_color` は、座標を [-1,1] で受けます。見た目を変える時は `*_default_style()` で推奨値を取り、欄を書き換えて渡します。

## サンプル

Package Manager でこのパッケージを選び、Samples から取り込みます。

| サンプル | 中身 | 要る物 |
|---|---|---|
| Shader Sample | マテリアルのトグルで、各ノイズ・フラクタル・ゼリージュを切り替えて見る unlit シェーダーとシーン | URP（`Core.hlsl` を include する） |
| Compute Particle Sample | `noise.cginc` の `random` と `curl_noise` を使う compute shader で動かすパーティクル（`SimpleMove`、`NoisedMove` の 2 シーン）。`Graphics.RenderMeshIndirect` で描く | URP（`Particle.shader` が `Core.hlsl` を include する）、compute shader が動くプラットフォーム |
| Compute Shader Sample | テクスチャをブロックに分けてアルファの平均を出し、RawImage に表示する compute shader。このパッケージの include は使わない | uGUI、compute shader が動くプラットフォーム。シーンのカメラに URP の追加データが付いているので、URP の無いプロジェクトでは Missing Script が出る |

- サンプルの C# スクリプトに asmdef はありません。取り込むと `Assembly-CSharp` にコンパイルされます（名前空間は `Sandbox`）
- シーンは Unity 6 で保存した物です

## ライセンス

MIT です。[LICENSE.md](LICENSE.md) を見てください。

`noise.cginc` の `simplex_noise` は [webgl-noise](https://github.com/ashima/webgl-noise)（Ashima Arts、MIT）を HLSL へ移して手を入れた物で、`simplex_noise_deriv` はそれを元にしています。再配布する時は、LICENSE.md の Third-Party Notices も含めてください。

## 確かめた事と確かめていない事

確かめた事（3.0.0。`blur.cginc` と Blur Sample を外した事。試した GPU は NVIDIA の 1 種だけ）:

- Unity 6000.7.0b1 + URP 17.7.0（Direct3D 12）: 3 つのサンプルを取り込んだ形と、6 本の cginc をすべて include するシェーダーを、取り込み直して、エラーが無い事。ライブラリから出る警告は 0 件、残る警告は Sample.shader の caustic の所の 1 件で、2.1.1 と同じ数。サンプルの compute shader 3 本はメッセージ無しで、サンプルの C# もコンパイルされる
- Unity 2022.3.62f3（Built-in、Direct3D 11）: 同じ検証用のシェーダーと、サンプルの compute shader 3 本・C# 2 本が、エラー無しで取り込まれる事。警告の数も 2.1.1 と同じ
- 上の 2 つの Unity で、残した関数を 256×256 の float の RenderTexture に描いて、2.1.1 と同じ値になる事

確かめた事（2.1.1。HLSL で結果が決まらない入力を無くした修正。試した GPU は NVIDIA の 1 種だけ）:

- Unity 6000.7.0b1 + URP 17.7.0（Direct3D 11 と Direct3D 12）: 当時の 4 つのサンプルを取り込んだ形と、当時の 7 本の cginc をすべて include するシェーダー（どちらも、3.0.0 で外した Blur Sample と `blur.cginc` を含む）が、エラー無しで取り込まれる事。ライブラリから出る警告は 0 件で、2.0.0 で記録した `voronoi_blur` の `pow` の警告は消えた。残る警告は Sample.shader の caustic の所の 1 件。サンプルの compute shader 3 本はメッセージ無しで、サンプルの C# もコンパイルされる
- Unity 2022.3.62f3（Built-in、Direct3D 11）: 同じ検証用のシェーダーと、サンプルの compute shader 3 本・C# 2 本が、エラー無しで取り込まれる事
- 数値: 2.1.0 と 2.1.1 の同じ関数を 256×256 の float の RenderTexture に描いて読み戻し、比べた。上の 2 つの Unity で同じ結果になった
  - 2.1.1 では、試した 12 通りのどれにも NaN と無限大が無い。2.1.0 では、`voronoi_blur`（`blur` が 0 と -1）、[0,1] の外の `ease_in_circ` と `ease_in`、`uv_to_polar` の中心、`growthPerQuarterTurn` が 1 と 0 の `log_spiral_coord`、`scale` が 0 の `fractal_kifs`、`zoomPerLoop` が負の `zoom_loop_scale`、推奨値の色の関数の原点、style の 2 つの欄を等しくした時、`fwidth` が 0 の時に NaN が出た
  - 結果が決まっていた所は一致した。`ease_out_back`・`ease_in_out_back`・`ease_in_circ`・`ease_in`、`uv_to_polar`（中心以外）、`ridge`（`edgePow` が 2、3、4、6）、座標を 100 倍した `fbm`、`blur` が 0.5 の `voronoi_blur`、`zoomPerLoop` が 2 の `zoom_loop_scale` は差が 5e-7 以下だった。推奨値の `fractal_*_color` 8 種と `zellige_color` の和も差 0 だった。ただし原点の 2×2 ピクセルは除く（2.1.0 では原点が NaN になり、`fwidth` を通して隣の 3 ピクセルにも広がる）
  - `voronoi` が変わったのは、2.1.0 が最近傍を取り違えていた所だけだった。ID で 9 ピクセル、F1 で 13 ピクセル、F2 で約 170 ピクセル。2.1.1 は 9×9 を総当たりした CPU の計算と一致した。2.1.1 の `voronoi`・`voronoi_blur` と、同じ式を写した CPU の計算との差は最大 6e-5
  - `sin` の前に角度を折り返す修正: 0〜46 万の引数で、GPU の `sin(x)` は正しい値との差が最大 0.066 だった。折り返してからの `sin` は 0.013 だった（引数が 1 万未満では 0.0011 と 0.00028）
- Compute Shader Sample の `computeAlpha.compute`（Unity 6000.7.0b1 の Direct3D 12 と 2022.3.62f3 の Direct3D 11）: 乱数のアルファを持つテクスチャを分けて平均した。大きさと分割数は 8×8、20×13、23×17、37×5、512×512、1×1 を 10 分割、5×5 を 2 分割、7×11 を 3 分割、500×3 を 7 分割。参照は、区画ごとの始まりと終わり（`floor(i * 大きさ / 分割数)` と `floor((i + 1) * 大きさ / 分割数)`、最低 1 画素）を並べ、画素ごとに属する区画（重なる時は番号の大きい方）を引いて作った。各区画の平均も、元の大きさへ戻した `ExpandTextureResult` の結果も、この参照と最大 1.6e-7（512×512 では 1.1e-6）の差で一致し、どの区画にも入らない画素は無かった。CPU で 1〜300 の大きさと 1〜40 の分割数を総当たりし、`ExpandTextureResult` の区画の式が上の定義と一致する事も確かめた。サンプルのシーンを Play しては確かめていない

確かめた事（2.0.0）:

- Unity 6000.7.0b1 + URP 17.7.0: 3 つのサンプルを取り込んだ形にして、シェーダーがエラー無しで取り込まれる事（警告は `pow` に負の値が入り得るという物が 2 件。`noise.cginc` の `voronoi_blur` と、Sample.shader の caustic の所）。サンプルの C# がコンパイルされ、4 つのシーンを開いて Missing Script が無く、スクリプトの欄（compute shader、マテリアル、テクスチャなど）がつながっている事
- Unity 6000.7.0b1 と 2022.3.62f3（Built-in）: 6 本の cginc をすべて include して関数を呼ぶ小さなシェーダーと、上の「使い方」のシェーダーが、エラー無しで取り込まれる事
- サンプルと検証用の compute shader の全カーネルが、FXC（`cs_5_0`）でエラー無しでコンパイルできる事
- 書き直した `fractal_apollonian`: Unity 6000.7.0b1 で 512×512 に描き、NaN と無限大が無い事（反復 8 回と 16 回、`strength` が 0 と負の時も）と、円の詰まった模様として見える事

確かめていない事:

- 実機・Direct3D 11 / 12 以外のグラフィックス API（Vulkan、Metal、モバイルなど）でのコンパイルと見た目
- サンプルを Play して、パーティクルや表示が意図どおりに動くか
- Unity 2022.3 でのサンプル（シーンは Unity 6 で保存した物）
- `package.json` の `"unity": "2022.3"` は宣言です。2022.3 で確かめたのは上の 2022.3.62f3 の事だけです
- XR の単一パス（Single Pass Instanced）: `Particle.shader` は対応していません。動くかどうかも確かめていません
- Compute Particle Sample の半透明の粒子は並べ替えずに描くので、重なった時の前後は GPU と描く順に任せています
