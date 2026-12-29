import { candidateApi } from "../../services/api";
import { useEffect, useMemo, useState } from "react";
import {
  BriefcaseBusiness,
  CalendarDays,
  CheckCircle2,
  FileText,
  GraduationCap,
  Link as LinkIcon,
  Mail,
  MapPin,
  Pencil,
  Phone,
  Save,
  Upload,
  UserRound,
  X,
} from "lucide-react";

import CandidateSidebar from "../../components/Candidate/CandidateSidebar";
import CandidateHeader from "../../components/Candidate/CandidateHeader";

import "../../styles/CandidatesCSS/CandidateProfile.css";

const initialProfile = {
  firstName: "",
  lastName: "",
  email: "",
  phone: "",
  dateOfBirth: "",

  professionalHeadline: "",
  currentJobTitle: "",
  currentCompany: "",
  experienceYears: "",

  preferredJobTitle: "",
  employmentType: "",
  preferredLocation: "",
  workMode: "",
  expectedSalary: "",

  degree: "",
  fieldOfStudy: "",
  institution: "",
  graduationYear: "",

  skills: [],
  bio: "",

  linkedInUrl: "",
  githubUrl: "",
  portfolioUrl: "",

  resumeFileName: "",
};

const skillSuggestions = [
  "C#",
  ".NET",
  "ASP.NET Core",
  "Web API",
  "React",
  "JavaScript",
  "TypeScript",
  "SQL Server",
  "MongoDB",
  "Azure",
  "AWS",
  "Docker",
  "Python",
  "Java",
];

function toForm(data, resumeFileName) {
  const fields = Object.fromEntries(Object.keys(initialProfile).map(key =>
    [key, String(data[key] ?? "")],
  ));
  const [firstName, ...rest] = data.name.trim().split(/\s+/);
  return {
    ...fields,
    firstName,
    lastName: rest.join(" "),
    dateOfBirth: fields.dateOfBirth.slice(0, 10),
    skills: fields.skills.split(",").map(skill => skill.trim()).filter(Boolean),
    resumeFileName,
  };
}

function toRequest(original, form) {
  // PUT replaces the entire profile, including fields outside this form.
  const data = { ...original };
  for (const [key, value] of Object.entries(form)) {
    if (["firstName", "lastName", "resumeFileName", "skills"].includes(key)) continue;
    data[key] = value.trim() || null;
  }
  data.name = [form.firstName.trim(), form.lastName.trim()].join(" ").trim();
  data.skills = form.skills.join(", ");
  for (const key of ["experienceYears", "expectedSalary", "graduationYear"]) {
    if (data[key] !== null) data[key] = Number(data[key]);
  }
  return data;
}

export default function CandidateProfile() {
  const [profile, setProfile] = useState(initialProfile);
  const [newSkill, setNewSkill] = useState("");
  const [editing, setEditing] = useState(true);
  const [saving, setSaving] = useState(false);
  const [message, setMessage] = useState("");

  const [original, setOriginal] = useState(null);
  const [resume, setResume] = useState(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let active = true;
    Promise.all([
      candidateApi.profile(),
      candidateApi.resume().catch(error => {
        if (error.status === 404) return null;
        throw error;
      }),
    ]).then(([data, file]) => {
      if (!active) return;
      setProfile(toForm(data, file?.fileName || file?.originalFileName || ""));
      setOriginal(data);
    }).catch(error => {
      if (active) setMessage("Unable to load profile. " + error.message);
    });
    return () => { active = false; };
  }, [attempt]);

  const profileCompletion = useMemo(() => {
    const requiredFields = [
      profile.firstName,
      profile.lastName,
      profile.email,
      profile.phone,
      profile.professionalHeadline,
      profile.currentJobTitle,
      profile.experienceYears,
      profile.preferredJobTitle,
      profile.employmentType,
      profile.preferredLocation,
      profile.workMode,
      profile.degree,
      profile.fieldOfStudy,
      profile.institution,
      profile.graduationYear,
      profile.bio,
      profile.skills.length > 0,
      profile.resumeFileName,
    ];

    const completed = requiredFields.filter(Boolean).length;

    return Math.round((completed / requiredFields.length) * 100);
  }, [profile]);

  const handleChange = (event) => {
    const { name, value } = event.target;

    setProfile((previous) => ({
      ...previous,
      [name]: value,
    }));
  };

  const addSkill = (skill) => {
    const normalizedSkill = skill.trim();

    if (!normalizedSkill) {
      return;
    }

    const exists = profile.skills.some(
      (item) => item.toLowerCase() === normalizedSkill.toLowerCase(),
    );

    if (exists) {
      setNewSkill("");
      return;
    }

    setProfile((previous) => ({
      ...previous,
      skills: [...previous.skills, normalizedSkill],
    }));

    setNewSkill("");
  };

  const removeSkill = (skillToRemove) => {
    setProfile((previous) => ({
      ...previous,
      skills: previous.skills.filter((skill) => skill !== skillToRemove),
    }));
  };

  const handleSkillKeyDown = (event) => {
    if (event.key === "Enter") {
      event.preventDefault();
      addSkill(newSkill);
    }
  };

  const handleResumeChange = (event) => {
    const file = event.target.files?.[0];

    if (!file) {
      return;
    }

    event.target.value = "";
    if (!/\.(pdf|docx)$/i.test(file.name) || !file.size || file.size > 5 * 1024 * 1024) {
      setMessage("Select a non-empty PDF or DOCX file up to 5 MB.");
      return;
    }
    setResume(file);
    setProfile((previous) => ({
      ...previous,
      resumeFileName: file.name,
    }));

    setMessage("");
  };

  const handleSave = async (event) => {
    event.preventDefault();

    if (!editing || saving || !original) return;
    const data = toRequest(original, profile);
    if (!profile.firstName.trim() || data.skills.length > 1000) {
      setMessage("Enter a first name and keep skills within 1,000 characters.");
      return;
    }
    let saved = false;
    try {
      setSaving(true);
      setMessage("");
      const updated = await candidateApi.updateProfile(data);
      saved = true;
      setOriginal(updated);
      let fileName = profile.resumeFileName;
      if (resume) {
        const uploaded = await candidateApi.uploadResume(resume);
        fileName = uploaded?.fileName || resume.name;
        setResume(null);
      }
      setProfile(toForm(updated, fileName));
      setNewSkill("");
      setEditing(false);
      setMessage("Profile updated successfully.");
    } catch (error) {
      setMessage((saved ? "Profile saved. Resume upload failed. " : "Profile save failed. ") + error.message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="candidate-profile-layout">
      <CandidateSidebar />

      <main className="candidate-profile-main">
        <CandidateHeader
          title="Profile"
          subtitle="Manage your personal and professional information."
        />

        {!original ? (
          <div role="status" className="candidate-profile-message">
            {message || "Loading profile..."}
            {message && <button type="button" onClick={() => {
              setMessage("");
              setAttempt(value => value + 1);
            }}>Retry</button>}
          </div>
        ) : (
        <form inert={saving} className="candidate-profile-content" onSubmit={handleSave}>
          {/* =====================================================
              PROFILE HEADER
          ====================================================== */}

          <section className="candidate-profile-overview">
            <div className="candidate-profile-avatar">
              {profile.firstName?.charAt(0)?.toUpperCase() || (
                <UserRound size={32} />
              )}
            </div>

            <div className="candidate-profile-overview-info">
              <span>Candidate Profile</span>

              <h1>
                {profile.firstName || profile.lastName
                  ? `${profile.firstName} ${profile.lastName}`.trim()
                  : "Complete your profile"}
              </h1>

              <p>
                {profile.professionalHeadline ||
                  "Add your professional headline to attract recruiters."}
              </p>
            </div>

            <div className="candidate-profile-overview-actions">
              {!editing && (
                <button
                  type="button"
                  className="candidate-profile-secondary-button"
                  onClick={() => { setEditing(true); setMessage(""); }}
                >
                  <Pencil size={16} />
                  Edit Profile
                </button>
              )}

              {editing && (
                <button
                  type="submit"
                  className="candidate-profile-primary-button"
                  disabled={saving}
                >
                  <Save size={16} />

                  {saving ? "Saving..." : "Save Profile"}
                </button>
              )}
            </div>
          </section>

          {/* =====================================================
              MESSAGE
          ====================================================== */}

          {message && (
            <div role="status" className="candidate-profile-message">
              {!editing && <CheckCircle2 size={17} />}
              <span>{message}</span>
            </div>
          )}

          {/* =====================================================
              PROFILE COMPLETION
          ====================================================== */}

          <section className="candidate-profile-completion">
            <div>
              <div className="candidate-profile-completion-title">
                <strong>Profile Completion</strong>
                <span>{profileCompletion}%</span>
              </div>

              <div className="candidate-profile-progress">
                <div
                  style={{
                    width: `${profileCompletion}%`,
                  }}
                />
              </div>

              <p>
                Complete your profile to improve your visibility to recruiters.
              </p>
            </div>
          </section>

          {/* =====================================================
              BASIC INFORMATION
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>01</span>
                <h2>Basic Information</h2>
                <p>Your personal information.</p>
              </div>
            </div>

            <div className="candidate-profile-form-grid">
              <FormField
                label="First Name"
                name="firstName"
                value={profile.firstName}
                onChange={handleChange}
                disabled={!editing}
                required
              />

              <FormField
                label="Last Name"
                name="lastName"
                value={profile.lastName}
                onChange={handleChange}
                disabled={!editing}
              />

              <FormField
                label="Email Address"
                name="email"
                type="email"
                value={profile.email}
                onChange={handleChange}
                disabled
                icon={<Mail size={16} />}
                required
              />

              <FormField
                label="Phone Number"
                name="phone"
                value={profile.phone}
                onChange={handleChange}
                disabled={!editing}
                icon={<Phone size={16} />}
                required
              />

              <FormField
                label="Date of Birth"
                name="dateOfBirth"
                type="date"
                value={profile.dateOfBirth}
                onChange={handleChange}
                disabled={!editing}
                icon={<CalendarDays size={16} />}
              />
            </div>
          </section>

          {/* =====================================================
              PROFESSIONAL INFORMATION
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>02</span>
                <h2>Professional Information</h2>
                <p>Tell recruiters about your current professional position.</p>
              </div>
            </div>

            <div className="candidate-profile-form-grid">
              <FormField
                label="Professional Headline"
                name="professionalHeadline"
                value={profile.professionalHeadline}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. Full Stack .NET Developer"
                required
              />

              <FormField
                label="Current Job Title"
                name="currentJobTitle"
                value={profile.currentJobTitle}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. Software Developer"
                required
              />

              <FormField
                label="Current Company"
                name="currentCompany"
                value={profile.currentCompany}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. ABC Technologies"
              />

              <FormField
                label="Total Experience"
                name="experienceYears"
                value={profile.experienceYears}
                onChange={handleChange}
                disabled={!editing}
                type="number" placeholder="e.g. 2"
                icon={<BriefcaseBusiness size={16} />}
                required
              />
            </div>
          </section>

          {/* =====================================================
              CAREER PREFERENCES
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>03</span>
                <h2>Career Preferences</h2>
                <p>Help recruiters understand what opportunities you want.</p>
              </div>
            </div>

            <div className="candidate-profile-form-grid">
              <FormField
                label="Preferred Job Title"
                name="preferredJobTitle"
                value={profile.preferredJobTitle}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. Backend Developer"
                required
              />

              <SelectField
                label="Employment Type"
                name="employmentType"
                value={profile.employmentType}
                onChange={handleChange}
                disabled={!editing}
                required
                options={[
                  ["Full Time", "Full Time"],
                  ["Part Time", "Part Time"],
                  ["Contract", "Contract"],
                  ["Internship", "Internship"],
                  ["Freelance", "Freelance"],
                ]}
              />

              <FormField
                label="Preferred Location"
                name="preferredLocation"
                value={profile.preferredLocation}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. Noida, Delhi NCR"
                icon={<MapPin size={16} />}
                required
              />

              <SelectField
                label="Work Mode"
                name="workMode"
                value={profile.workMode}
                onChange={handleChange}
                disabled={!editing}
                required
                options={[
                  ["On-site", "On-site"],
                  ["Hybrid", "Hybrid"],
                  ["Remote", "Remote"],
                ]}
              />

              <FormField
                label="Expected Annual Salary (INR)"
                name="expectedSalary"
                value={profile.expectedSalary}
                onChange={handleChange}
                disabled={!editing}
                type="number" placeholder="e.g. 600000"
              />
            </div>
          </section>

          {/* =====================================================
              EDUCATION
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>04</span>
                <h2>Education</h2>
                <p>Your highest or most relevant educational qualification.</p>
              </div>
            </div>

            <div className="candidate-profile-form-grid">
              <SelectField
                label="Highest Degree"
                name="degree"
                value={profile.degree}
                onChange={handleChange}
                disabled={!editing}
                required
                options={[
                  ["High School", "High School"],
                  ["Diploma", "Diploma"],
                  ["Bachelor's Degree", "Bachelor's Degree"],
                  ["Master's Degree", "Master's Degree"],
                  ["MBA", "MBA"],
                  ["MCA", "MCA"],
                  ["PhD", "PhD"],
                ]}
              />

              <FormField
                label="Field of Study"
                name="fieldOfStudy"
                value={profile.fieldOfStudy}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. Computer Science"
                required
              />

              <FormField
                label="University / Institution"
                name="institution"
                value={profile.institution}
                onChange={handleChange}
                disabled={!editing}
                icon={<GraduationCap size={16} />}
                required
              />

              <FormField
                label="Graduation Year"
                name="graduationYear"
                type="number"
                value={profile.graduationYear}
                onChange={handleChange}
                disabled={!editing}
                placeholder="e.g. 2025"
                required
              />
            </div>
          </section>

          {/* =====================================================
              SKILLS
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>05</span>
                <h2>Skills</h2>
                <p>
                  Add the skills that recruiters should find in your profile.
                </p>
              </div>
            </div>

            <div className="candidate-profile-skills-container">
              <div className="candidate-profile-skill-input">
                <input
                  type="text"
                  value={newSkill}
                  disabled={!editing}
                  onChange={(event) => setNewSkill(event.target.value)}
                  onKeyDown={handleSkillKeyDown}
                  placeholder="Type a skill and press Enter"
                />

                <button
                  type="button"
                  disabled={!editing}
                  onClick={() => addSkill(newSkill)}
                >
                  Add
                </button>
              </div>

              <div className="candidate-profile-skills">
                {profile.skills.map((skill) => (
                  <span key={skill}>
                    {skill}

                    {editing && (
                      <button
                        type="button"
                        onClick={() => removeSkill(skill)}
                        aria-label={`Remove ${skill}`}
                      >
                        <X size={13} />
                      </button>
                    )}
                  </span>
                ))}
              </div>

              {editing && (
                <div className="candidate-profile-suggestions">
                  <small>Suggested skills</small>

                  <div>
                    {skillSuggestions.map((skill) => (
                      <button
                        type="button"
                        key={skill}
                        onClick={() => addSkill(skill)}
                      >
                        + {skill}
                      </button>
                    ))}
                  </div>
                </div>
              )}
            </div>
          </section>

          {/* =====================================================
              PROFESSIONAL SUMMARY
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>06</span>
                <h2>Professional Summary</h2>
                <p>Give recruiters a short overview of your profile.</p>
              </div>
            </div>

            <textarea
              className="candidate-profile-textarea"
              name="bio"
              value={profile.bio}
              onChange={handleChange}
              disabled={!editing}
              placeholder="Write a professional summary describing your experience, skills, achievements and career goals..."
              rows={7} maxLength={500}
              required
            />
          </section>

          {/* =====================================================
              SOCIAL LINKS
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>07</span>
                <h2>Professional Links</h2>
                <p>Connect your professional profiles and portfolio.</p>
              </div>
            </div>

            <div className="candidate-profile-form-grid">
              <FormField
                label="LinkedIn" name="linkedInUrl" type="url"
                value={profile.linkedInUrl} onChange={handleChange} disabled={!editing}
              />
              <FormField
                label="GitHub" name="githubUrl" type="url"
                value={profile.githubUrl} onChange={handleChange} disabled={!editing}
              />
              <FormField
                label="Portfolio Website" type="url"
                name="portfolioUrl"
                value={profile.portfolioUrl}
                onChange={handleChange}
                disabled={!editing}
                placeholder="https://yourportfolio.com"
                icon={<LinkIcon size={16} />}
              />
            </div>
          </section>

          {/* =====================================================
              RESUME
          ====================================================== */}

          <section className="candidate-profile-section">
            <div className="candidate-profile-section-heading">
              <div>
                <span>08</span>
                <h2>Resume</h2>
                <p>
                  Upload your latest resume so recruiters can review your
                  profile.
                </p>
              </div>
            </div>

            <div className="candidate-profile-resume">
              <div className="candidate-profile-resume-icon">
                <FileText size={25} />
              </div>

              <div className="candidate-profile-resume-info">
                <strong>
                  {resume && "Pending save: "}{profile.resumeFileName || "No resume uploaded"}
                </strong>

                <small>PDF or DOCX • Maximum file size 5 MB</small>
              </div>

              {editing && (
                <label className="candidate-profile-upload-button">
                  <Upload size={16} />
                  {resume ? "Change selected file" : "Upload Resume"}
                  <input
                    type="file"
                    accept=".pdf,.docx"
                    onChange={handleResumeChange}
                  />
                </label>
              )}
            </div>
          </section>

          {/* =====================================================
              BOTTOM SAVE
          ====================================================== */}

          {editing && (
            <div className="candidate-profile-save-bar">
              <div>
                <strong>Ready to update your profile?</strong>
                <span>
                  Make sure your information is accurate before saving.
                </span>
              </div>

              <button
                type="submit"
                className="candidate-profile-primary-button"
                disabled={saving}
              >
                <Save size={16} />
                {saving ? "Saving..." : "Save Profile"}
              </button>
            </div>
          )}
          {editing && message && <p role="alert">{message}</p>}
        </form>
        )}
      </main>
    </div>
  );
}

/* =========================================================
   FORM FIELD
========================================================= */

function FormField({
  label,
  name,
  type = "text",
  value,
  onChange,
  disabled,
  placeholder,
  icon,
  required = false,
}) {
  return (
    <label className="candidate-profile-field">
      <span>
        {label}

        {required && <b>*</b>}
      </span>

      <div className="candidate-profile-input-wrapper">
        {icon}

        <input
          min={name === "graduationYear" ? 1950 : type === "number" ? 0 : undefined}
          max={{ graduationYear: 2200, experienceYears: 60, expectedSalary: 100000000 }[name]}
          step={name === "expectedSalary" ? "0.01" : undefined}
          type={type}
          name={name}
          value={value}
          onChange={onChange}
          disabled={disabled}
          placeholder={placeholder}
          required={required}
        />
      </div>
    </label>
  );
}

/* =========================================================
   SELECT FIELD
========================================================= */

function SelectField({
  label,
  name,
  value,
  onChange,
  disabled,
  options,
  required = false,
}) {
  return (
    <label className="candidate-profile-field">
      <span>
        {label}

        {required && <b>*</b>}
      </span>

      <select
        name={name}
        value={value}
        onChange={onChange}
        disabled={disabled}
        required={required}
      >
        <option value="">Select {label}</option>

        {options.map(([value, label]) => (
          <option value={value} key={value}>
            {label}
          </option>
        ))}
      </select>
    </label>
  );
}
