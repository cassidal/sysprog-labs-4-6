namespace Sysprog.App;

public static class Samples
{
    public const string DefaultSample = """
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
            """;

    public const string ExternalRelativeSample = """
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
            """;

    public const string ExternalMixedSample = """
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
            """;

    public const string DirectSample = """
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
            """;

    public const string RelativeSample = """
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
            """;

    public const string MixedSample = """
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
            """;

    public const string AllDirectivesSample = """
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
            """;

    public const string AllCommandsSample = """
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
            """;

    public const string NonzeroStartSample = """
            PROG  START   100
            L1  LOADR1  B1
            B1  WORD    40
                END
            """;

    public const string DuplicateLabelSample = """
            PROG  START
                JMP     L1
            B1  WORD    40
            B1  BYTE    12
            L1  LOADR1  B1
                END
            """;

    public const string UnknownCommandSample = """
            PROG  START
            L1  LOADR1  B1
                MOV     R1  R2
            B1  WORD    40
                END
            """;

    public const string NoEndSample = """
            PROG  START
            L1  LOADR1  B1
            B1  WORD    40
            """;

    public const string TextAfterEndSample = """
            PROG  START
            L1  LOADR1  B1
            B1  WORD    40
                END
                JMP     L1
            """;

    public const string UndefinedLabelSample = """
            PROG  START
            L1  LOADR1  B1
                JMP     L9
            B1  WORD    40
                END
            """;

    public const string UndefinedRelativeLabelSample = """
            PROG  START
            L1  LOADR1  [B1]
                JMP     [L9]
            B1  WORD    40
                END
            """;

    public const string ExternalAfterCommandSample = """
            FIRST START
                EXTDEF  BUF
            PROC  LOADR1  BUF
                EXTREF  STR2
            BUF   WORD    3
                END
            """;

    public const string UndefinedExternalNameSample = """
            FIRST START
                EXTDEF  BUF   STR9
            PROC  LOADR1  BUF
            BUF   WORD    3
                END
            """;

    public const string RelativeExternalReferenceSample = """
            FIRST START
                EXTREF  STR2
            PROC  LOADR1  [STR2]
                END
            """;

    public const string ExternalReferenceLabelSample = """
            FIRST START
                EXTREF  STR2
            PROC  LOADR1  STR2
            STR2  WORD    3
                END
            """;

    public const string ControlSectionSample = """
            MAIN  START   0
                EXTREF  PRINT
            ENTRY CALL    PRINT
                RET
            LIB   CSECT   ENTRY
                EXTDEF  PRINT
            PRINT INT     1
                RET
                END     PRINT
            """;

    public const string SectionsSample = """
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
            """;

    public const string SameLabelInSectionsSample = """
            PROG  START
            DATA  WORD    1
                JMP     DATA
            OTHER CSECT
            DATA  WORD    2
                JMP     [DATA]
                END
            """;

    public const string DuplicateExportSample = """
            PROG  START
                EXTDEF  DATA
            DATA  WORD    1
            OTHER CSECT
                EXTDEF  DATA
            DATA  WORD    2
                END
            """;

    public const string DuplicateSectionSample = """
            PROG  START
            DATA  WORD    1
            PROG  CSECT
                RET
                END
            """;

    public const string CrossSectionSample = """
            PROG  START
            DATA  WORD    1
            OTHER CSECT
                JMP     DATA
                END
            """;

    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>
    {
        ["По умолчанию: внешние имена и ссылки, прямая адресация (без ошибок)"] = DefaultSample,
        ["Внешние имена, только относительная адресация (без ошибок)"] = ExternalRelativeSample,
        ["Внешние имена и ссылки, смешанная адресация (без ошибок)"] = ExternalMixedSample,
        ["Только прямая адресация, без внешних имён (без ошибок)"] = DirectSample,
        ["Только относительная адресация, без внешних имён (без ошибок)"] = RelativeSample,
        ["Смешанная адресация, без внешних имён (без ошибок)"] = MixedSample,
        ["Все директивы (без ошибок)"] = AllDirectivesSample,
        ["Все команды ТКО (без ошибок)"] = AllCommandsSample,
        ["Управляющие секции CSECT: MAIN и LIB (без ошибок)"] = ControlSectionSample,
        ["Управляющие секции CSECT: PROG и A2 (без ошибок)"] = SectionsSample,
        ["Одинаковые локальные метки в разных секциях (без ошибок)"] = SameLabelInSectionsSample,
        ["Ошибка: START не с адреса 0"] = NonzeroStartSample,
        ["Ошибка: повторная метка"] = DuplicateLabelSample,
        ["Ошибка: неизвестная команда"] = UnknownCommandSample,
        ["Ошибка: нет END"] = NoEndSample,
        ["Ошибка: текст после END"] = TextAfterEndSample,
        ["Ошибка: EXTREF после команды"] = ExternalAfterCommandSample,
        ["Ошибка: внешнее имя из EXTDEF не определено"] = UndefinedExternalNameSample,
        ["Ошибка: внешняя ссылка в [ ]"] = RelativeExternalReferenceSample,
        ["Ошибка: метка совпадает с внешней ссылкой"] = ExternalReferenceLabelSample,
        ["Ошибка: одно внешнее имя экспортируют две секции"] = DuplicateExportSample,
        ["Ошибка: повторное имя секции"] = DuplicateSectionSample,
        ["Ошибка при завершении секции: метка другой секции без EXTREF"] = CrossSectionSample,
        ["Ошибка при завершении секции: метка не определена"] = UndefinedLabelSample,
        ["Ошибка при завершении секции: метка в [ ] не определена"] = UndefinedRelativeLabelSample,
    };
}
