#!/bin/bash
dotnet publish -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true
cp -R bin/Release/*/osx-arm64/publish/* StudyBlocker.app/Contents/MacOS/
chmod +x StudyBlocker.app/Contents/MacOS/StudyBlockerMac
codesign --force --deep --sign - StudyBlocker.app
rm -rf /Applications/StudyBlocker.app
cp -R StudyBlocker.app /Applications/
touch /Applications/StudyBlocker.app
echo "✅ Приложение в папке Программы успешно обновлено!"
