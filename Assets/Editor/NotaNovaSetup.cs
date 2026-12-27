using UnityEditor;

[InitializeOnLoad]
static class NotaNovaSetup
{
    static NotaNovaSetup()
    {
        // 不再在编辑器启动时强行把 activeInputHandler 从 1 改回 2
    }
}