namespace Sysprog.App;

public static class Samples
{
    public const string DefaultSample = DirectSample;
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

    public const string ForwardReferencesSample = """
            PROG START
                LOADR1 VALUE
                LOADR2 [VALUE]
                JMP [FIN]
            VALUE WORD 7
            FIN SAVER1 VALUE
                JMP [FIN]
                END
            """;

    public static IReadOnlyDictionary<string, string> All { get; } = new Dictionary<string, string>
    {
        ["По умолчанию: только прямая адресация (без ошибок)"] = DirectSample,
        ["Только относительная адресация (без ошибок)"] = RelativeSample,
        ["Смешанная адресация (без ошибок)"] = MixedSample,
        ["Ссылки вперёд на одну метку: прямая и относительная (без ошибок)"] = ForwardReferencesSample,
        ["Все директивы (без ошибок)"] = AllDirectivesSample,
        ["Все команды ТКО (без ошибок)"] = AllCommandsSample,
        ["Ошибка: START не с адреса 0"] = NonzeroStartSample,
        ["Ошибка: повторная метка"] = DuplicateLabelSample,
        ["Ошибка: неизвестная команда"] = UnknownCommandSample,
        ["Ошибка: нет END"] = NoEndSample,
        ["Ошибка: текст после END"] = TextAfterEndSample,
        ["Ошибка на END: метка не определена"] = UndefinedLabelSample,
        ["Ошибка на END: метка в [ ] не определена"] = UndefinedRelativeLabelSample,
    };
}
