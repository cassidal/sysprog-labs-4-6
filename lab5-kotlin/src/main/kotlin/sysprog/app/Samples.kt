package sysprog.app

object Samples {
    @JvmField val DIRECT_SAMPLE = """
            PROG  START
                JMP     L1
            B1  WORD    40
            B3  BYTE    C"Hello!"
            B4  BYTE    12
            L1  LOADR1  B1
                LOADR2  B4
                ADD     R1  R2
                SAVER1  B1
                INT     200
                END
            """.trimIndent() + "\n"

    @JvmField val RELATIVE_SAMPLE = """
            PROG  START
                JMP     [L1]
            B1  WORD    40
            B3  BYTE    C"Hello!"
            B4  BYTE    12
            L1  LOADR1  [B1]
                LOADR2  [B4]
                ADD     R1  R2
                SAVER1  [B1]
                INT     200
                END
            """.trimIndent() + "\n"

    @JvmField val MIXED_SAMPLE = """
            PROG  START
                JMP     [L1]
            B1  WORD    40
            B3  BYTE    C"Hello!"
            B4  BYTE    12
            L1  LOADR1  B1
                LOADR2  [B4]
                ADD     R1  R2
                SAVER1  B1
                INT     200
                JMP     [L1]
                END
            """.trimIndent() + "\n"

    @JvmField val ALL_DIRECTIVES_SAMPLE = """
            PROG  START   0
            A1  RESB    10
            A2  RESW    20
            B1  WORD    4096
            B2  BYTE    X"2F4C008A"
            B3  BYTE    C"Hello world"
            B4  BYTE    128
            L1  LOADR1  B1
                LOADR2  [B4]
                ADD     R1  R2
                SAVER1  A2
                INT     200
                END     L1
            """.trimIndent() + "\n"

    @JvmField val ALL_COMMANDS_SAMPLE = """
            MAIN  START
            BEGIN CALL    [SUBR]
                INT     33
            SUBR  LOADR1  X1
                LOADR2  X2
                MUL     R1  R2
                SUB     R1  R2
                SAVER1  [RES]
                RET
            X1  WORD    7
            X2  WORD    3
            RES RESW    1
                END     BEGIN
            """.trimIndent() + "\n"

    @JvmField val NONZERO_START_SAMPLE = """
            PROG  START   100
            L1  LOADR1  B1
            B1  WORD    40
                END
            """.trimIndent() + "\n"

    @JvmField val DUPLICATE_LABEL_SAMPLE = """
            PROG  START
                JMP     L1
            B1  WORD    40
            B1  BYTE    12
            L1  LOADR1  B1
                END
            """.trimIndent() + "\n"

    @JvmField val UNKNOWN_COMMAND_SAMPLE = """
            PROG  START
            L1  LOADR1  B1
                MOV     R1  R2
            B1  WORD    40
                END
            """.trimIndent() + "\n"

    @JvmField val NO_END_SAMPLE = """
            PROG  START
            L1  LOADR1  B1
            B1  WORD    40
            """.trimIndent() + "\n"

    @JvmField val TEXT_AFTER_END_SAMPLE = """
            PROG  START
            L1  LOADR1  B1
            B1  WORD    40
                END
                JMP     L1
            """.trimIndent() + "\n"

    @JvmField val UNDEFINED_LABEL_SAMPLE = """
            PROG  START
            L1  LOADR1  B1
                JMP     L9
            B1  WORD    40
                END
            """.trimIndent() + "\n"

    @JvmField val UNDEFINED_RELATIVE_LABEL_SAMPLE = """
            PROG  START
            L1  LOADR1  [B1]
                JMP     [L9]
            B1  WORD    40
                END
            """.trimIndent() + "\n"

    @JvmField val FORWARD_REFERENCES_SAMPLE = """
            PROG START
                LOADR1 VALUE
                LOADR2 [VALUE]
                JMP [FIN]
            VALUE WORD 7
            FIN SAVER1 VALUE
                JMP [FIN]
                END
            """.trimIndent() + "\n"

    @JvmField val DEFAULT_SAMPLE = DIRECT_SAMPLE
    @JvmField val ALL = linkedMapOf(
        "По умолчанию: только прямая адресация (без ошибок)" to DIRECT_SAMPLE,
        "Только относительная адресация (без ошибок)" to RELATIVE_SAMPLE,
        "Смешанная адресация (без ошибок)" to MIXED_SAMPLE,
        "Ссылки вперёд на одну метку: прямая и относительная (без ошибок)" to FORWARD_REFERENCES_SAMPLE,
        "Все директивы (без ошибок)" to ALL_DIRECTIVES_SAMPLE,
        "Все команды ТКО (без ошибок)" to ALL_COMMANDS_SAMPLE,
        "Ошибка: START не с адреса 0" to NONZERO_START_SAMPLE,
        "Ошибка: повторная метка" to DUPLICATE_LABEL_SAMPLE,
        "Ошибка: неизвестная команда" to UNKNOWN_COMMAND_SAMPLE,
        "Ошибка: нет END" to NO_END_SAMPLE,
        "Ошибка: текст после END" to TEXT_AFTER_END_SAMPLE,
        "Ошибка на END: метка не определена" to UNDEFINED_LABEL_SAMPLE,
        "Ошибка на END: метка в [ ] не определена" to UNDEFINED_RELATIVE_LABEL_SAMPLE,
    )
}
