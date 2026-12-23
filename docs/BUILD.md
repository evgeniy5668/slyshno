# Сборка настольных версий

Проверенный путь сборки обеих платформ начинается на Windows x64. Команды ниже выполняются из корня нового клона в PowerShell 7. Установка системных инструментов и загрузка зависимостей требуют сети. Обычным пользователям достаточно [готового пакета](https://github.com/evgeniy5668/slyshno/releases).

## Инструменты

- Python 3.11.9+ с поддержкой tarfile.extractall(filter="data"). Проверяйте версию командой python --version. Пакеты для генерации графики указаны в requirements-build.txt.
- Visual Studio 2022 Build Tools с C++ x64, MSVC 14.44.35207, CRT 14.44.35112 и Windows SDK 10.0.26100.0. Сверьте каталоги в product2/native.ps1 со своей установкой. При замене CRT проверьте список файлов в product2/files.txt и условия распространения.
- .NET Framework 4.8 с WPF и штатным Framework64/v4.0.30319/csc.exe. Для тестов интерфейса нужен интерактивный рабочий стол.

~~~powershell
git clone https://github.com/evgeniy5668/slyshno.git
Set-Location slyshno
python -m venv .venv
. ./.venv/Scripts/Activate.ps1
python -m pip install -r requirements-build.txt
python work/fetch.py
python work/verify.py
python work/stage.py
~~~

Проверяйте код завершения каждой команды. При несовпадении SHA-256 остановитесь и проверьте источник. Не подменяйте ожидаемый хеш значением из ошибки. Для автономной сборки заранее положите шесть файлов из списка work/verify.py в work/GigaAM-v3. Сценарий stage.py создаёт новый work/runtime и откажется перезаписывать существующий. Повторный запуск для неизменённых зависимостей не нужен.

## Windows

~~~powershell
./product2/release.ps1
./product2/test.ps1
python product2/mutations.py
~~~

Сначала собираются C++ движок и трей, затем панель, удаление и установщик. В dist/2.3.2 появятся EXE, ZIP и SHA-256. Список включаемых файлов задан в product2/files.txt. Для нового компонента обновите его явно.

Тесты имитируют E_INVALIDARG, прогоняют преобразование PCM и очередь, длинную синтетическую встречу, проверку панели, установку и удаление в отдельной папке. Проверьте PASS, отсутствие исключений и совпадение двух хешей Markdown в конце. Тесты оставляют данные в build/v2. Для быстрой проверки драйвера без реальных устройств выполните команды ниже.

~~~powershell
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /unsafe /codepage:65001 /out:build\v2\FaultCheck.exe product2\Audio.cs product2\FaultCheck.cs
./build/v2/FaultCheck.exe
~~~

## Mac

Сначала выполните сборку Windows. Она готовит общие ресурсы в build/v2/app. Затем на том же ПК выполните

~~~powershell
python mac/fetch.py
python mac/package.py
~~~

mac/fetch.py проверяет SHA-256 архивов Zig 0.14.1, apple-codesign 0.29.0 и библиотек sherpa-onnx Universal 2 и распаковывает их в build/mac. mac/build.py собирает два среза Mach-O и объединяет их. mac/package.py создаёт локальную подпись ad hoc, проверяет страницы кода, ресурсы и права файлов ZIP. Результат в dist/Mac. Для проверки HTML нужны Chrome и пакет playwright, команда python mac/check_guide.py.

На macOS 15+ из клона выполните следующую команду после установки приложения. Она использует встроенный звуковой пример и временные каталоги.

~~~bash
bash mac/check-mac.sh "/Applications/Слышно.app"
~~~

Отдельно проверьте разрешения, оба уровня, паузу, восстановление и обновление на устройстве. Структурная проверка не заменяет эти испытания.

## Компоненты

- [GigaAM v3 Russian CTC с пунктуацией, INT8](https://huggingface.co/csukuangfj/sherpa-onnx-nemo-ctc-punct-giga-am-v3-russian-2025-12-16) и тестовый пример взяты из одного репозитория. [Лицензия модели MIT](https://huggingface.co/csukuangfj/sherpa-onnx-nemo-ctc-punct-giga-am-v3-russian-2025-12-16/blob/main/LICENSE) включена в поставку как GigaAM-LICENSE.txt.
- [sherpa-onnx 2.0.3](https://github.com/k2-fsa/sherpa-onnx/releases/tag/v2.0.3), Apache 2.0. Файл LICENSE внутри пакетов относится к sherpa-onnx.
- ONNX Runtime 1.28.2, [MIT](../work/ORT-LICENSE) и [уведомления](../work/ORT-ThirdPartyNotices.txt).
- Шрифт Onest и его производные Prism Text и Prism Display, [SIL OFL 1.1](../product2/OFL.txt).
- [Распространяемые библиотеки Microsoft Visual C++](https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files) поставляются по условиям Microsoft.
- [MIT в корне](../LICENSE) относится к собственному коду проекта.
