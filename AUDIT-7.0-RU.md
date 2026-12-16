> Исторический отчёт о разработке 7.0.0. Актуальные изменения 7.0.1, включая сборку ассетов v3, описаны в ASSETS-FIX-RU.md и Alga.wwwcore/README.md.

> Исторический отчёт о предыдущей архитектуре. Актуальное состояние — AUDIT-7.0-VENDORED-RU.md.

# Alga.wwwcore 7.0.0 — подготовка Native AOT

## Итоги

На базе оптимизированной версии 6.1.0. Основной API Root, WriteHtml, TryWriteHtml, Js/Css scheme.json сохранён. TargetFramework остаётся net10.0, версия пакета 7.0.0. В core больше нет сторонних NuGet-пакетов; NUglify 1.21.17 вынесен в отдельный адаптер и инструмент сборки.

| Компонент | Изменение |
|---|---|
| wwwcore.csproj | Анализаторы AOT/trim/single-file; предупреждения об AOT/trimming переводятся в ошибки. Метаданные IsAotCompatible включаются после проверки через AlgaVerifiedAot. PublishAot задаётся в executable. |
| JsonBuilder | Убран DefaultJsonTypeInfoResolver, нет неявной сериализации Object. Типизированные примитивы, JsonNode/JsonElement, коллекции и словари, новый overload с JsonTypeInfo для DTO. WriteTo пишет в Utf8JsonWriter без дополнительного DOM. |
| SchemaOrgJsonBuilder | Сохранены публичные fluent-методы, работает поверх нового JSON builder. |
| TelegramInitDataValidator | Source-generated контекст вместо Deserialize по Reflection. |
| BaseMetaGenerator и AppJs | JsonEncodedText создаёт безопасные JS string literals без вызова serializer с reflection-based defaults. |
| JS/CSS | Интерфейс IAssetMinifier и build-time инструмент. AOT runtime не содержит NUglify. Cache key и content hash согласованы между инструментом и Root; версия формата изменена. Отдельный флаг RequirePrebuiltAssets. |
| PageCssFile | GeneratedRegex вместо создания regex вручную; фиксированный LF-разделитель бандла. |
| Smoke | ASP.NET Core native executable с проверкой DynamicCodeSupported=false и reflection-based JSON disabled, выдаёт HTML, page model, JSON-LD, статические ресурсы. |
| Тесты | Проверки предыдущей версии, JSON с отключённым Reflection, custom DTO, schema.org, Telegram parser, prebuilt и invalidation, minifier errors. |
| check-aot.sh | Повторяемый сценарий запуска JIT тестов, Native AOT publish/test, prebuild и HTTP smoke. |

## Решения для миграции

1. Использовать AssetTool на build machine перед публикацией MoonaShopApi. Runtime использует prebuilt bundle по тому же хешу и может завершить запуск при отсутствии assets, если включён RequirePrebuiltAssets. По умолчанию без assets и минификатора генерируются raw-версии. Для JIT стартовой минификации нужен явный адаптер.
2. Старые файлы 6.1.0 сохранены на диске, но версия хеша изменилась. HTTP-cache regex с .min/.raw и 64 hex остаётся актуальным.
3. Custom DTO передавать в JsonBuilder с JsonTypeInfo<T>. Произвольные неизвестные типы теперь не сериализуются неявно; выдаётся понятное исключение. Это осознанное изменение major release. Примитивы, JsonNode, типичные коллекции и fluent SchemaOrg API сохранены.
4. Native AOT активируется в MoonaShopApi.csproj, а не в библиотеке. Не подключать NUglify адаптер к AOT хосту.
5. PWA файлы по-прежнему создаются/обновляются Root, поэтому wwwroot должен быть доступен для записи при необходимости. Не включено агрессивное кеширование HTML или API.
6. Не включено InvariantGlobalization, чтобы сохранить культуры и форматы MOONA.
7. Реальный MoonaShopApi отсутствует в архиве: его DIWarm, endpoints, JSON DTO и сторонние библиотеки требуют отдельного аудита.

## Статус проверки

- Исходники проверены на оставшиеся вызовы сериализации через Reflection; core использует source-generated контексты или JsonTypeInfo, типизированные writer/JsonNode API.
- JS-шаблоны AppJs и service worker, обработка Telegram URL проверены в Node.js.
- Проекты проверены на корректность XML; script проверки shell синтаксически валиден.
- SDK .NET в данном окружении не установлен; код C# не был скомпилирован, Native AOT publish/линковка и HTTP smoke не выполнялись. Тесты есть, но нельзя утверждать подтверждённую AOT-совместимость до выполнения check-aot.sh. IsAotCompatible не выставлен безусловно. Пакет NuGet не опубликован.
- Количественного ускорения не измерено. Прогноз: перенос минификации на build time уменьшает работу при старте, потоковый JSON уменьшает лишнюю DOM-работу, а Native AOT потенциально сокращает cold start и RSS. Скорость прогретого HTTP/JIT необходимо замерять на целевом Linux.
