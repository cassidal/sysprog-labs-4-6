#!/bin/sh
set -eu
cd "$(dirname "$0")"
if [ "$(uname -s)" = "Darwin" ] && [ -z "${JAVA_HOME:-}" ]; then
    lab_java_home=$(/usr/libexec/java_home -v 21 2>/dev/null || /usr/libexec/java_home -v 17 2>/dev/null || true)
    if [ -n "$lab_java_home" ]; then
        JAVA_HOME="$lab_java_home"
        export JAVA_HOME
    fi
fi
mvn -q package
if [ -n "${JAVA_HOME:-}" ]; then
    exec "$JAVA_HOME/bin/java" -jar target/lab4-kotlin-1.0-jar-with-dependencies.jar
fi
exec java -jar target/lab4-kotlin-1.0-jar-with-dependencies.jar
