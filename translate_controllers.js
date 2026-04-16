const fs = require('fs');
const path = require('path');

const replaceInFile = (filePath, replacements) => {
    let content = fs.readFileSync(filePath, 'utf8');
    for (let r of replacements) {
        content = content.replace(r.from, r.to);
    }
    fs.writeFileSync(filePath, content, 'utf8');
};

const controllersDir = path.join(__dirname, 'src', 'SupportSphere.Web', 'Controllers');

// AutomationController
let acPath = path.join(controllersDir, 'AutomationController.cs');
replaceInFile(acPath, [
    { from: /_localizer\["Create rule"\]/g, to: '_localizer["Créer une règle"]' },
    { from: /_localizer\["Edit"\]/g, to: '_localizer["Édition"]' },
    { from: /_localizer\["Rule not found."\]/g, to: '_localizer["Règle introuvable."]' },
    { from: /_localizer\["Rule name is required."\]/g, to: '_localizer["Le nom de la règle est requis."]' },
    { from: /_localizer\["Condition and action values must be valid JSON."\]/g, to: '_localizer["Les valeurs de condition et d\'action doivent être au format JSON valide."]' },
    { from: /_localizer\["Automation rule saved."\]/g, to: '_localizer["Règle d\'automatisation enregistrée."]' },
    { from: /_localizer\["No rule order submitted."\]/g, to: '_localizer["Aucun ordre de règle soumis."]' },
    { from: /_localizer\["Rule order payload is invalid."\]/g, to: '_localizer["La charge utile de l\'ordre des règles est invalide."]' }
]);

// DashboardController
let dcPath = path.join(controllersDir, 'DashboardController.cs');
replaceInFile(dcPath, [
    { from: /_localizer\["Unassigned"\]/g, to: '_localizer["Non assigné"]' }
]);

// SlaSettingsController
let scPath = path.join(controllersDir, 'SlaSettingsController.cs');
replaceInFile(scPath, [
    { from: /_localizer\["SLA policy settings saved."\]/g, to: '_localizer["Paramètres de politique SLA enregistrés."]' },
    { from: /_localizer\["System"\]/g, to: '_localizer["Système"]' }
]);

// TicketsController
let tcPath = path.join(controllersDir, 'TicketsController.cs');
replaceInFile(tcPath, [
    { from: /_localizer\["Comment cannot be empty."\]/g, to: '_localizer["Le commentaire ne peut pas être vide."]' }
]);

// UserManagementController
let mcPath = path.join(controllersDir, 'UserManagementController.cs');
replaceInFile(mcPath, [
    { from: /_localizer\["Password is required for new users."\]/g, to: '_localizer["Le mot de passe est requis pour les nouveaux utilisateurs."]' },
    { from: /_localizer\["Please correct the highlighted errors."\]/g, to: '_localizer["Veuillez corriger les erreurs surlignées."]' },
    { from: /_localizer\["User updated."\]/g, to: '_localizer["Utilisateur mis à jour."]' },
    { from: /_localizer\["User created."\]/g, to: '_localizer["Utilisateur créé."]' },
    { from: /_localizer\["User enabled."\]/g, to: '_localizer["Utilisateur activé."]' },
    { from: /_localizer\["User disabled."\]/g, to: '_localizer["Utilisateur désactivé."]' },
    { from: /_localizer\["User deleted."\]/g, to: '_localizer["Utilisateur supprimé."]' }
]);

console.log('All replacements done!');