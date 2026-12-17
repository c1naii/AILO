# Выпуски AILO

Публикация кода, тегов и релизов выполняется после прямого указания владельца проекта. Обычная сборка и коммиты сами по себе не публикуют установщик.

## Перед публикацией

1. Обновите версию в `src/Browser.cs`, `src/app.manifest`, `ui/index.html`, `installer/AILO.iss` и `tests/identity.ps1`.
2. Запустите `Build.cmd`, `Package.cmd`, `node --test tests/search.test.js` и `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/update.ps1`. Для интерфейса используйте `tests/smoke.ps1` и подходящие сценарии из карты проекта.
3. Сверьте `git diff --cached --name-only` и запустите `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/public-tree.ps1`. Скриншоты должны быть из тестового профиля. Локальный профиль, рабочие журналы, Obsidian, кэши и установщики исключены из Git.
4. Запишите изменения и проверки в заметку о выпуске Obsidian.

## Публикация и установка

Загрузите проверенный коммит в `main`. После разрешения отправьте соответствующий тег `vX.Y.Z`. GitHub Actions собирает установщик на Windows, прикладывает его как `AILO-Setup-x64.exe` и публикует стабильный выпуск после загрузки файла.

Прямая ссылка всегда указывает на последний стабильный выпуск:

[Скачать установщик AILO](https://github.com/c1naii/AILO/releases/latest/download/AILO-Setup-x64.exe)

Откройте страницу выпуска и проверьте скачивание, имя файла, версию и SHA‑256 из [GitHub REST API](https://docs.github.com/en/rest/releases/assets). Автообновление принимает только более свежий стабильный выпуск из раздела Releases репозитория `c1naii/AILO`. Оно проверяет путь загрузки, размер, хэш и метаданные установщика. Файл повторно проверяется после закрытия браузера. Установщик не завершает работу AILO принудительно.
