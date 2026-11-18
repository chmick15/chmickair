using ChMickair.Sim;
using NUnit.Framework;

// Indicateur d'approche (ApproachAdvisor, Lot 2) : niveaux (préparation, vert, orange, rouge), règle en cause et conseil.
// Les limites sont celles de Paraglider : descente 2,5 m/s, dérive 2 m/s, vitesse alignée 7 m/s, voile fermée 25 %.
namespace ChMickair.Sim.Tests
{
    [TestFixture]
    public class ApproachAdviceTests
    {
        static ApproachReading Read(float h, float collapsed = 0f, float d = 1f, float l = 0.3f, float a = 4f, bool flying = true)
            => ApproachAdvisor.Evaluate(flying, h, collapsed, d, l, a);

        [Test]
        public void Rien_hors_vol_ou_au_dessus_de_15_m()
        {
            Assert.AreEqual(ApproachLevel.Hidden, Read(16f).Level);
            Assert.AreEqual(ApproachLevel.Hidden, Read(2f, flying: false).Level);
        }

        [Test]
        public void Preparation_entre_3_et_15_m()
        {
            Assert.AreEqual(ApproachLevel.Prep, Read(10f, d: 5f).Level, "la préparation ne juge pas encore");
            Assert.AreEqual(ApproachLevel.Prep, Read(3.5f).Level);
        }

        [Test]
        public void Vert_quand_toutes_les_limites_sont_tenues()
        {
            var r = Read(2.5f, d: 1f, l: 0.3f, a: 4f);
            Assert.AreEqual(ApproachLevel.Good, r.Level);
            Assert.AreEqual(ApproachAdvice.None, r.Advice);
        }

        [Test]
        public void Freins_a_fond_sous_2_m_meme_en_vert()
        {
            Assert.AreEqual(ApproachAdvice.FullBrake, Read(1.5f, d: 1f).Advice);
        }

        [Test]
        public void Rouge_sur_la_descente_conseille_d_arrondir_plus_tard_et_plus_ferme()
        {
            var r = Read(1.8f, d: 2.6f);
            Assert.AreEqual(ApproachLevel.Bad, r.Level);
            Assert.AreEqual(ApproachIssue.Descent, r.Issue);
            Assert.AreEqual(ApproachAdvice.FullBrake, r.Advice, "sous 2 m, les freins à fond priment");
            Assert.AreEqual(ApproachAdvice.Flare, Read(2.5f, d: 2.6f).Advice);
        }

        [Test]
        public void Rouge_sur_la_derive_dit_face_au_vent()
        {
            var r = Read(2.8f, l: 2.1f);
            Assert.AreEqual(ApproachIssue.Lateral, r.Issue);
            Assert.AreEqual(ApproachAdvice.Wind, r.Advice);
        }

        [Test]
        public void Rouge_sur_la_vitesse_dit_de_freiner_progressivement()
        {
            var r = Read(2.8f, a: 7.5f);
            Assert.AreEqual(ApproachIssue.Fast, r.Issue);
            Assert.AreEqual(ApproachAdvice.Brake, r.Advice);
        }

        [Test]
        public void Voile_fermee_demande_de_relacher_les_freins()
        {
            var r = Read(2.8f, collapsed: 0.3f);
            Assert.AreEqual(ApproachLevel.Bad, r.Level);
            Assert.AreEqual(ApproachIssue.Closed, r.Issue);
            Assert.AreEqual(ApproachAdvice.Release, r.Advice);
        }

        [Test]
        public void Orange_quand_une_valeur_approche_sa_limite()
        {
            // 2,2 m/s de descente = 88 % de 2,5 : orange, la descente en cause.
            var r = Read(2.5f, d: 2.2f);
            Assert.AreEqual(ApproachLevel.Near, r.Level);
            Assert.AreEqual(ApproachIssue.Descent, r.Issue);
            Assert.AreEqual(ApproachAdvice.Flare, r.Advice);
            // Sous 2 m, l'orange garde aussi les freins à fond.
            Assert.AreEqual(ApproachAdvice.FullBrake, Read(1.8f, d: 2.2f).Advice);
        }

        [Test]
        public void Vert_en_dessous_de_80_pour_cent()
        {
            Assert.AreEqual(ApproachLevel.Good, Read(2.5f, d: 1.9f, l: 1.5f, a: 5f).Level);   // 1,9/2,5 = 76 %
        }
    }
}
