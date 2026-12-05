using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        public static void UpdateAldricInHall() => UpdateHallVisitor((builder, desk, people, camera, at) => builder.AddAldric(desk, people, camera, at));

        public static void UpdateFangInHall() => UpdateHallVisitor((builder, desk, people, camera, at) => builder.AddFang(desk, people, camera, at));

        private static void UpdateHallVisitor(Action<HallBuilder, GuildDesk, Transform, Camera, Vector3> install)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var builder = new HallBuilder
            {
                pixelSprite = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Бумажные спрайты.mat"),
                contact = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Тень спрайта.mat")
            };
            var desk = UnityEngine.Object.FindFirstObjectByType<GuildDesk>();
            var people = GameObject.Find("Персонажи · 2D");
            var courtyard = GameObject.Find("Во дворе");
            if (!desk || !people || !courtyard || !Camera.main || !builder.pixelSprite || !builder.contact)
                throw new InvalidOperationException("Could not find the character anchors or materials.");
            install(builder, desk, people.transform, Camera.main, courtyard.transform.position);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the visitor in the guild hall.");
        }

        private void AddAldric(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            const string name = GuildDesk.AldricName;
            Transform existing = people.Find(name);
            GuildActor aldric = existing ? existing.GetComponent<GuildActor>() :
                Actor(people, camera, name, "Aldric", courtyard, 2.09f, 6);
            Describe(aldric, name, "Седой Волк · мечник", Talent.Guard | Talent.Trail | Talent.Runes | Talent.Investigation,
                new AdventurerStats(9, 7, 5, 8, 9, 4),
                "Я Альдрик Вальд. В Северную кампанию меня звали Седым Волком. Неплохое было прозвище, пока не придумали такое же двум собакам.",
                "Ветеран Северной кампании. Охота на крупных чудовищ и разведка проклятых территорий.",
                "Последнее поручение — экспедиция в руины Чёрного собора. Отметка о возвращении отсутствует.");
            aldric.gameObject.SetActive(false);
            VisitorWithoutCard(desk, aldric);
            EditorUtility.SetDirty(desk);
        }

        private static void VisitorWithoutCard(GuildDesk desk, GuildActor actor)
        {
            var visitor = Visit(actor, DayPeriod.Day, GuildRank.A,
                "Добрый день, начальница. Есть работа для старика? Ранг A. Желательно поручение, где не придётся ждать сопровождение.",
                bluffChance: 0);
            visitor.startsRegistered = false;
            desk.ConfigureAldric(visitor, new[]
            {
                Mission("Чудовище у горного перевала", "Начальница караула Эда",
                    "На перевале пропали две вьючные лошади. Дозор оставит сигнальный огонь. Нужно отыскать чудовище и обезопасить путь для обозов.",
                    "Подписанный акт осмотра перевала.", Talent.Guard | Talent.Trail, new AdventurerStats(9, 7, 1, 8, 9, 3), GuildRank.A, 5, 54,
                    "Дозор осмотрел тропу и снова пропустил обозы.", "Обозы пришлось развернуть. Чудовище ушло на дальний склон.",
                    canKill: true, proof: Proof(GuildProof.Kind.Document, "Акт перевального дозора", "Обозы снова идут. Вот акт караула. Печать Эды я проверил сам.", 36)),
                Mission("Осмотр разрушенного святилища", "Хранитель городских меж",
                    "Проверь наружные знаки и занеси на карту уцелевшие проходы. Внутреннюю дверь требуется оставить запертой.",
                    "Карта и оттиск защитного знака.", Talent.Trail | Talent.Runes, new AdventurerStats(4, 6, 6, 8, 7, 2), GuildRank.A, 2, 47,
                    "Границу руин нанесли на карту, внутреннюю дверь оставили закрытой.",
                    "Обвал перекрыл наружную галерею. Карту вернули без двух отметок.",
                    proof: Proof(GuildProof.Kind.Document, "Карта святилища", "Дверь я не тронул. На карте есть оба прохода и копия знака.", 37)),
                Mission("Древняя печать в пустой крепости", "Городская картографка",
                    "Проверь кладку вокруг старой печати. Сними оттиск, если линии остались читаемыми. При первых признаках обвала вернись по северной галерее.",
                    "Оттиск и маршрут обхода.", Talent.Runes | Talent.Investigation, new AdventurerStats(5, 7, 8, 9, 8, 2), GuildRank.A, 4, 58,
                    "Картографка получила оттиск и закрыла опасный участок обхода.",
                    "Часть кладки осыпалась. Оттиск пришлось оставить на месте.",
                    canKill: true, proof: Proof(GuildProof.Kind.Document, "Оттиск крепостной печати", "Линии читаются, северный проход отмечен. Вот оттиск.", 38))
            });
        }
    }
}
