package sysprog.app

object Samples {
    @JvmField val DEFAULT_SAMPLE = """
            FIRST START
                EXTDEF  BUF   STR1
                EXTREF  STR2
            PROC  LOADR1  STR3
                LOADR2  STR2
                ADD     R1  R2
                SAVER1  REZ
                JMP     PROC
            STR1  WORD    3
            STR3  WORD    1
            REZ   RESW    1
            BUF   BYTE    C"Hello!"
                END
            """.trimIndent() + "\n"

    @JvmField val EXTERNAL_RELATIVE_SAMPLE = """
            FIRST START
                EXTDEF  BUF   STR1
            PROC  LOADR1  [STR3]
                LOADR2  [STR1]
                ADD     R1  R2
                SAVER1  [REZ]
                JMP     [PROC]
            STR1  WORD    3
            STR3  WORD    1
            REZ   RESW    1
            BUF   BYTE    C"Hello!"
                END
            """.trimIndent() + "\n"

    @JvmField val EXTERNAL_MIXED_SAMPLE = """
            FIRST START
                EXTDEF  BUF   STR1
                EXTREF  STR2  SUBR
            PROC  LOADR1  [STR3]
                LOADR2  STR2
                ADD     R1  R2
                SAVER1  REZ
                CALL    SUBR
                JMP     [PROC]
            STR1  WORD    3
            STR3  WORD    1
            REZ   RESW    1
            BUF   BYTE    C"Hello!"
                END
            """.trimIndent() + "\n"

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

    @JvmField val EXTERNAL_AFTER_COMMAND_SAMPLE = """
            FIRST START
                EXTDEF  BUF
            PROC  LOADR1  BUF
                EXTREF  STR2
            BUF   WORD    3
                END
            """.trimIndent() + "\n"

    @JvmField val UNDEFINED_EXTERNAL_NAME_SAMPLE = """
            FIRST START
                EXTDEF  BUF   STR9
            PROC  LOADR1  BUF
            BUF   WORD    3
                END
            """.trimIndent() + "\n"

    @JvmField val RELATIVE_EXTERNAL_REFERENCE_SAMPLE = """
            FIRST START
                EXTREF  STR2
            PROC  LOADR1  [STR2]
                END
            """.trimIndent() + "\n"

    @JvmField val EXTERNAL_REFERENCE_LABEL_SAMPLE = """
            FIRST START
                EXTREF  STR2
            PROC  LOADR1  STR2
            STR2  WORD    3
                END
            """.trimIndent() + "\n"

    @JvmField val CONTROL_SECTION_SAMPLE = """
            MAIN  START   0
                EXTREF  PRINT
            ENTRY CALL    PRINT
                RET
            LIB   CSECT   ENTRY
                EXTDEF  PRINT
            PRINT INT     1
                RET
                END     PRINT
            """.trimIndent() + "\n"

    @JvmField val SECTIONS_SAMPLE = """
            PROG  START   0
                EXTDEF  D23
                EXTDEF  D4
                EXTREF  D2
                EXTREF  D546
            D4    RESB    10
            D23   RESB    10
                JMP     [D4]
                SAVER1  D546
                RESB    10
            A2    CSECT
                EXTDEF  D42
                EXTREF  D4
            D42   SAVER1  D4
                INT     200
                END
            """.trimIndent() + "\n"

    @JvmField val SAME_LABEL_IN_SECTIONS_SAMPLE = """
            PROG  START
            DATA  WORD    1
                JMP     DATA
            OTHER CSECT
            DATA  WORD    2
                JMP     [DATA]
                END
            """.trimIndent() + "\n"

    @JvmField val DUPLICATE_EXPORT_SAMPLE = """
            PROG  START
                EXTDEF  DATA
            DATA  WORD    1
            OTHER CSECT
                EXTDEF  DATA
            DATA  WORD    2
                END
            """.trimIndent() + "\n"

    @JvmField val DUPLICATE_SECTION_SAMPLE = """
            PROG  START
            DATA  WORD    1
            PROG  CSECT
                RET
                END
            """.trimIndent() + "\n"

    @JvmField val CROSS_SECTION_SAMPLE = """
            PROG  START
            DATA  WORD    1
            OTHER CSECT
                JMP     DATA
                END
            """.trimIndent() + "\n"

    @JvmField val ALL = linkedMapOf(
        "По умолчанию: внешние имена и ссылки, прямая адресация (без ошибок)" to DEFAULT_SAMPLE,
        "Внешние имена, только относительная адресация (без ошибок)" to EXTERNAL_RELATIVE_SAMPLE,
        "Внешние имена и ссылки, смешанная адресация (без ошибок)" to EXTERNAL_MIXED_SAMPLE,
        "Только прямая адресация, без внешних имён (без ошибок)" to DIRECT_SAMPLE,
        "Только относительная адресация, без внешних имён (без ошибок)" to RELATIVE_SAMPLE,
        "Смешанная адресация, без внешних имён (без ошибок)" to MIXED_SAMPLE,
        "Все директивы (без ошибок)" to ALL_DIRECTIVES_SAMPLE,
        "Все команды ТКО (без ошибок)" to ALL_COMMANDS_SAMPLE,
        "Управляющие секции CSECT: MAIN и LIB (без ошибок)" to CONTROL_SECTION_SAMPLE,
        "Управляющие секции CSECT: PROG и A2 (без ошибок)" to SECTIONS_SAMPLE,
        "Одинаковые локальные метки в разных секциях (без ошибок)" to SAME_LABEL_IN_SECTIONS_SAMPLE,
        "Ошибка: START не с адреса 0" to NONZERO_START_SAMPLE,
        "Ошибка: повторная метка" to DUPLICATE_LABEL_SAMPLE,
        "Ошибка: неизвестная команда" to UNKNOWN_COMMAND_SAMPLE,
        "Ошибка: нет END" to NO_END_SAMPLE,
        "Ошибка: текст после END" to TEXT_AFTER_END_SAMPLE,
        "Ошибка: EXTREF после команды" to EXTERNAL_AFTER_COMMAND_SAMPLE,
        "Ошибка: внешнее имя из EXTDEF не определено" to UNDEFINED_EXTERNAL_NAME_SAMPLE,
        "Ошибка: внешняя ссылка в [ ]" to RELATIVE_EXTERNAL_REFERENCE_SAMPLE,
        "Ошибка: метка совпадает с внешней ссылкой" to EXTERNAL_REFERENCE_LABEL_SAMPLE,
        "Ошибка: одно внешнее имя экспортируют две секции" to DUPLICATE_EXPORT_SAMPLE,
        "Ошибка: повторное имя секции" to DUPLICATE_SECTION_SAMPLE,
        "Ошибка при завершении секции: метка другой секции без EXTREF" to CROSS_SECTION_SAMPLE,
        "Ошибка при завершении секции: метка не определена" to UNDEFINED_LABEL_SAMPLE,
        "Ошибка при завершении секции: метка в [ ] не определена" to UNDEFINED_RELATIVE_LABEL_SAMPLE,
    )
}
