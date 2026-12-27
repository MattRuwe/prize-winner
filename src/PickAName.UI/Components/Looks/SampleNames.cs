namespace PickAName.UI.Components.Looks;

/// <summary>
/// The made-up names in the still picture on the home and create pages, drawn at random for each visit (PR-UI-14).
/// </summary>
public static class SampleNames
{
    /// <summary>As many as the fullest picture shows (Game show's board).</summary>
    public const int Count = 15;

    /// <summary>The longest name that fits every look's sticker, tile and ball.</summary>
    public const int MaxLength = 6;

    /// <summary>
    /// First names only, and hundreds of them, so a visitor seldom sees the same ones again. Most are ones an American
    /// audience recognizes; about one in five is from another background (PR-UI-14).
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        "Aaron", "Abby", "Adam", "Alan", "Albert", "Alex", "Alexis", "Alice", "Allie", "Alyssa", "Amanda", "Amber",
        "Amy", "Andrea", "Andrew", "Andy", "Angela", "Angie", "Anna", "Annie", "April", "Ariel", "Ashley", "Aubrey",
        "Audrey", "Austin", "Autumn", "Ava", "Bailey", "Barb", "Becca", "Becky", "Ben", "Beth", "Betsy", "Betty",
        "Bill", "Blake", "Bob", "Bonnie", "Brad", "Brady", "Brandy", "Brenda", "Brent", "Brett", "Brian", "Brooke",
        "Bruce", "Bryan", "Bryce", "Caleb", "Calvin", "Carl", "Carla", "Carly", "Carol", "Carrie", "Carter", "Casey",
        "Cathy", "Chad", "Chase", "Cheryl", "Chloe", "Chris", "Cindy", "Claire", "Clara", "Clay", "Cody", "Cole",
        "Colin", "Connie", "Connor", "Cooper", "Corey", "Craig", "Curtis", "Daisy", "Dale", "Dan", "Dana", "Daniel",
        "Danny", "Darren", "Dave", "David", "Dawn", "Dean", "Debbie", "Denise", "Dennis", "Derek", "Devin", "Diana",
        "Diane", "Don", "Donna", "Doug", "Drew", "Dustin", "Dylan", "Earl", "Eddie", "Elaine", "Eli", "Ella", "Ellen",
        "Emily", "Emma", "Eric", "Erica", "Erin", "Ethan", "Evan", "Eve", "Faith", "Fran", "Frank", "Fred", "Gabe",
        "Gail", "Gary", "Gavin", "George", "Gina", "Glenn", "Gloria", "Grace", "Grant", "Greg", "Hailey", "Haley",
        "Hank", "Hannah", "Harry", "Hazel", "Heidi", "Helen", "Henry", "Holly", "Hope", "Hunter", "Ian", "Irene",
        "Isaac", "Ivy", "Jack", "Jackie", "Jacob", "Jake", "James", "Jamie", "Jan", "Jane", "Janet", "Jared", "Jason",
        "Jean", "Jeff", "Jen", "Jenna", "Jenny", "Jeremy", "Jerry", "Jesse", "Jill", "Jim", "Jimmy", "Joan", "Joanna",
        "Joe", "Joel", "John", "Jon", "Jordan", "Josh", "Joy", "Joyce", "Judy", "Julia", "Julie", "June", "Justin",
        "Kara", "Karen", "Kate", "Katie", "Kathy", "Kayla", "Keith", "Kelly", "Ken", "Kendra", "Kerry", "Kevin",
        "Kim", "Kirk", "Kristy", "Kurt", "Kyle", "Lance", "Larry", "Laura", "Lauren", "Leah", "Lee", "Leo", "Leslie",
        "Levi", "Liam", "Lily", "Linda", "Lisa", "Logan", "Lori", "Louis", "Lucas", "Lucy", "Luke", "Lydia", "Lynn",
        "Mandy", "Marcia", "Marcus", "Mark", "Martha", "Martin", "Mary", "Mason", "Matt", "Megan", "Mel", "Mia",
        "Micah", "Mike", "Mindy", "Mitch", "Molly", "Monica", "Morgan", "Nancy", "Naomi", "Nate", "Nathan", "Neil",
        "Nicole", "Nick", "Noah", "Nora", "Norman", "Oliver", "Olivia", "Oscar", "Owen", "Paige", "Pam", "Parker",
        "Pat", "Patty", "Paul", "Paula", "Peggy", "Penny", "Pete", "Peter", "Phil", "Quinn", "Rachel", "Ralph",
        "Randy", "Ray", "Renee", "Rhonda", "Rick", "Riley", "Rita", "Rob", "Robert", "Robin", "Rodney", "Roger",
        "Ron", "Rose", "Ross", "Roy", "Ruby", "Russ", "Ruth", "Ryan", "Sadie", "Sally", "Sam", "Sandy", "Sara",
        "Sarah", "Scott", "Sean", "Seth", "Shane", "Sharon", "Shawn", "Sheila", "Shelby", "Shelly", "Sierra",
        "Sophia", "Stacy", "Steve", "Stella", "Sue", "Susan", "Sydney", "Tammy", "Tanya", "Tara", "Taylor", "Ted",
        "Teresa", "Terry", "Tim", "Tina", "Todd", "Tom", "Tommy", "Tony", "Tonya", "Tracy", "Travis", "Trent",
        "Trevor", "Troy", "Tyler", "Vicki", "Violet", "Wade", "Walt", "Wanda", "Warren", "Wayne", "Wendy", "Wes",
        "Will", "Wyatt", "Zach", "Zoe",

        "Aisha", "Akira", "Amara", "Amina", "Amir", "Ananya", "Andres", "Anika", "Anya", "Arjun", "Asha", "Bao",
        "Bianca", "Camila", "Carlos", "Chidi", "Dario", "Deepa", "Diego", "Elena", "Emeka", "Emre", "Esme", "Farah",
        "Fatima", "Felix", "Freya", "Hana", "Hiro", "Hugo", "Imani", "Ines", "Ingrid", "Ivan", "Jamal", "Javier",
        "Jin", "Jorge", "Jose", "Juan", "Kai", "Kaito", "Kavya", "Keisha", "Kenji", "Kofi", "Lars", "Layla", "Leila",
        "Linh", "Lucia", "Luis", "Malik", "Marco", "Maria", "Mateo", "Mei", "Miguel", "Mina", "Mira", "Nadia", "Nia",
        "Nikhil", "Nina", "Noor", "Olga", "Omar", "Pablo", "Pedro", "Priya", "Rafael", "Raj", "Ravi", "Rosa",
        "Sanjay", "Selena", "Sofia", "Soren", "Suki", "Tariq", "Tomas", "Uma", "Wei", "Yara", "Yuki", "Yusuf",
        "Zainab", "Zara",
    ];

    /// <summary>A new set of names, no two the same.</summary>
    public static string[] Draw()
    {
        var names = All.ToArray();
        Random.Shared.Shuffle(names);
        return names[..Count];
    }
}
