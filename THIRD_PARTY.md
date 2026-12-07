# 第三方组件

| 组件 | 本地证据及上游 | 许可证 |
| --- | --- | --- |
| llama.cpp、ggml、mtmd | Windows x64 CPU b7524，提交 5ee4e43。官方 ZIP `llama-b7524-bin-win-cpu-x64.zip` 的 SHA-256 为 `6a01d72ec6fd000da974b8ab553f71dff594a10991ec36394ca103bbdf79a644`，已核验。本机运行时的 16 个 EXE/DLL 全部与包内对应文件匹配。[官方发行](https://github.com/ggml-org/llama.cpp/releases/tag/b7524) | MIT |
| libcurl | 本地版本 8.6.0。b7524 官方构建配置引用 curl-for-win `8.6.0_6`，本地 DLL 与 b7524 包内的 DLL 哈希一致。该包内的 `LICENSE-curl` 也与本地副本一致。单独打包该 DLL 时，仍须核对其编译进的第三方库授权及通知。[下载配置](https://github.com/ggml-org/llama.cpp/blob/b7524/.github/actions/windows-setup-curl/action.yml) · [curl 许可证](https://curl.se/docs/copyright.html) | curl License |
| Qwen2.5-1.5B-Instruct-GGUF | Q4_K_M。旧下载脚本指向 Qwen ModelScope 仓库。本地哈希与脚本及 [Qwen 官方文件](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/blob/main/qwen2.5-1.5b-instruct-q4_k_m.gguf)公开值一致。 | Apache-2.0 |
| OpenMP | 本地 `libomp140.x86_64.dll` 与 b7524 包内文件一致。发行工作流从 Visual Studio 2022 Enterprise 的 `debug_nonredist` 目录复制它。[b7524 工作流](https://github.com/ggml-org/llama.cpp/blob/b7524/.github/workflows/release.yml) | 该 DLL 排除在项目再分发范围之外。[Microsoft OpenMP 文档](https://learn.microsoft.com/en-us/cpp/build/reference/openmp-enable-openmp-2-0-support?view=msvc-170) |
| cpp-httplib、nlohmann/json、linenoise | b7524 包附带三者的许可证，均与本机运行时中的副本哈希一致。组件的具体版本未单独确认。 | 前两者为 MIT，linenoise 为 BSD 两条款许可（BSD-2-Clause）。 |

Git 仓库提供应用源码、构建说明及上游引用。二进制和模型由读者从相应上游获取。本地第三方许可证原件随本机运行时保存。将来如另行发布安装包，须为实际随包分发的文件核对许可及附带声明。

[llama.cpp 安全公告](https://github.com/ggml-org/llama.cpp/security/advisories/GHSA-3p4r-fq3f-q74v)的受影响范围包含 b7524。[curl 8.6.0 安全公告](https://curl.se/docs/vuln-8.6.0.html)列有已知漏洞，实际影响取决于构建及使用路径。b7524 在此记录为原有运行时的来源。

## 本地 SHA-256

模型已与上游公开值比对。其余哈希用于后续比对。

| 文件 | SHA-256 |
| --- | --- |
| ggml-base.dll | E56F433B01FCBA9ADEA2057F97E7FFD024009FB55784A356F5D2A6EFDC7E193A |
| ggml-cpu-alderlake.dll | 336A8EF9154E6D96D9F0986309086FEC674157C93A38994546467E0E77F35836 |
| ggml-cpu-haswell.dll | C621BC773F98816978CFBDB45221814FF7ED0BAB88899844FE21F9D122418C81 |
| ggml-cpu-icelake.dll | 2F33FB4B9ED3E53350699F3A4CB98B1A76773BF1C925AE7B299A3975103FAEC5 |
| ggml-cpu-sandybridge.dll | 8446A5FB301756E3B30DDCBF23D5A2015760142AB549632CC8F849503A03178D |
| ggml-cpu-sapphirerapids.dll | 036C2D53E13F82B6E099CCD76B0EBE61F47B145074B37933AC29AF58E11BC9CB |
| ggml-cpu-skylakex.dll | A39A8710ED44A2B87AAADB0E707FF500D6FA9347562BE99884167BD343672B79 |
| ggml-cpu-sse42.dll | AD51AFC0EAC56B821D88B48C3DB3B6E15C124BCE2301626E357ACA1B08FAC27F |
| ggml-cpu-x64.dll | 20744737C93A868E62ECE46B0E1122DB1D9558A575D21BD53722FEEA5518C4B0 |
| ggml-rpc.dll | 7A4B03D42DF7129D593CA46249B0A367471B7A97330E004BE562985CD42D9A4D |
| ggml.dll | B00DB8175B296AA8CF186D724215E794520081EBE686DDC3A8F5081E258EE831 |
| libcurl-x64.dll | 5BD5FDA8CF2BEF630DD4EED5E60B65AF2AED9C76C1818C36133701C09CF6D0AC |
| libomp140.x86_64.dll | 9AB1CB787E52B2A36133899C01C1DB1F876067D1471CD224EAD85F40A8152B99 |
| LICENSE-curl | 55F407E7E7100C3188C8988374F472E0A7C0ECAF7EE3FF4796EA391274CC346D |
| LICENSE-httplib | D5EAB7EE2ADB2247B367450741F932C6820A883A45EA682A4E2588A8D28B88E9 |
| LICENSE-jsonhpp | 61E08DA79C44061654015CE6B0C4061C23EE1DD18237FBF09E9BFDA3C0EA2831 |
| LICENSE-linenoise | 6D7830BC0B53FA551168EF13B12E27073F451EDD751D4B4B2FF03442CFE77378 |
| LICENSE-llama.cpp | E562A2DDFAF8280537795AC5ECD34E3012B6582A147EF69BA6A6A5C08C84757D |
| LICENSE-Qwen | 832DD9E00A68DD83B3C3FB9F5588DAD7DCF337A0DB50F7D9483F310CD292E92E |
| llama-server.exe | F72A8EC385BB9CC9350F313B9CE385D3127A709E0A1BF34795803CD9A2D517CC |
| llama.dll | 760CC7E92C06E51938E5200CAE5549698511F4B6C58C117ECCF44227E9709D7B |
| model.gguf | 6A1A2EB6D15622BF3C96857206351BA97E1AF16C30D7A74EE38970E434E9407E |
| mtmd.dll | CB6F7347BED815E7BAC93FB1739E2B61ADBC4F717EF3797C6BE0FCE8EAD5261D |
